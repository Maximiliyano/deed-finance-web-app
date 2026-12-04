using Deed.Application.BankNotifications.Import;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.BankNotifications;

public sealed class BankTransactionImporterTests
{
    private readonly ICapitalRepository _capitals = Substitute.For<ICapitalRepository>();
    private readonly IExpenseRepository _expenses = Substitute.For<IExpenseRepository>();
    private readonly IIncomeRepository _incomes = Substitute.For<IIncomeRepository>();
    private readonly IBankCategorySuggester _suggester = Substitute.For<IBankCategorySuggester>();
    private readonly IBankTransferImporter _transfers = Substitute.For<IBankTransferImporter>();
    private readonly IBankDebtImporter _debts = Substitute.For<IBankDebtImporter>();
    private readonly IBankRuleRepository _rules = Substitute.For<IBankRuleRepository>();
    private readonly ICategoryRepository _categories = Substitute.For<ICategoryRepository>();
    private readonly IBankAutomation _automation = Substitute.For<IBankAutomation>();
    private readonly BankTransactionImporter _sut;
    private readonly Capital _capital = new(1) { Name = "Card", Balance = 1000m, Currency = CurrencyType.UAH };
    private readonly BankConnection _connection = new(7)
    {
        EncryptedToken = "enc",
        AccountIban = "UA1",
        CapitalId = 1,
        ExpenseCategoryId = 5,
        IncomeCategoryId = 6
    };

    public BankTransactionImporterTests()
    {
        _capitals.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(_capital);

        _rules.GetByUserAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(new List<BankRule>());
        _transfers
            .ImportAsync(Arg.Any<BankConnection>(), Arg.Any<BankNotification>(), Arg.Any<int>(), Arg.Any<decimal?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());
        _debts
            .ImportAsync(Arg.Any<BankConnection>(), Arg.Any<BankNotification>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        _automation
            .DecideAsync(Arg.Any<BankConnection>(), Arg.Any<BankNotification>(), Arg.Any<CancellationToken>())
            .Returns(BankAutomationDecision.Continue);

        _sut = new BankTransactionImporter(_capitals, _expenses, _incomes, _suggester, _transfers, _debts, _rules, _categories, _automation);
    }

    [Fact]
    public async Task ImportAsync_ManagedCapital_ImportsIncomeImmediately()
    {
        // Arrange
        _capital.IsManaged = true;
        var notification = Notification(BankTransactionDirection.Incoming, 30000m);

        // Act
        var result = await _sut.ImportAsync(_connection, notification, null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _incomes.Received(1).Create(Arg.Is<Income>(i => i.Amount == 30000m && i.CategoryId == 6));
    }

    [Fact]
    public async Task ImportAsync_Outgoing_CreatesExpenseAndReducesBalance()
    {
        // Arrange
        var notification = Notification(BankTransactionDirection.Outgoing, 150m);

        // Act
        var result = await _sut.ImportAsync(_connection, notification, null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _expenses.Received(1).Create(Arg.Is<Expense>(e =>
            e.Amount == 150m && e.CapitalId == 1 && e.CategoryId == 5 && e.CreatedBy == "owner" && e.Purpose == "Silpo - Groceries"));
        _incomes.DidNotReceive().Create(Arg.Any<Income>());
        _capital.Balance.Should().Be(850m);
        notification.ImportStatus.Should().Be(BankImportStatus.Imported);
    }

    [Fact]
    public async Task ImportAsync_Incoming_CreatesIncomeAndIncreasesBalance()
    {
        // Arrange
        var notification = Notification(BankTransactionDirection.Incoming, 200m);

        // Act
        var result = await _sut.ImportAsync(_connection, notification, null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _incomes.Received(1).Create(Arg.Is<Income>(i => i.Amount == 200m && i.CategoryId == 6));
        _capital.Balance.Should().Be(1200m);
    }

    [Fact]
    public async Task ImportAsync_SuggestionFound_WinsOverTheConnectionDefault()
    {
        // Arrange
        var notification = Notification(BankTransactionDirection.Outgoing, 10m);
        _suggester.SuggestAsync(notification, Arg.Any<CancellationToken>()).Returns(new BankCategorySuggestion(1, "Groceries"));

        // Act
        var result = await _sut.ImportAsync(_connection, notification, null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _expenses.Received(1).Create(Arg.Is<Expense>(e => e.CategoryId == 1));
    }

    [Fact]
    public async Task ImportAsync_NoSuggestion_UsesTheConnectionDefault()
    {
        // Arrange
        var notification = Notification(BankTransactionDirection.Incoming, 10m);
        _suggester.SuggestAsync(notification, Arg.Any<CancellationToken>()).Returns((BankCategorySuggestion?)null);

        // Act
        await _sut.ImportAsync(_connection, notification, null, CancellationToken.None);

        // Assert
        _incomes.Received(1).Create(Arg.Is<Income>(i => i.CategoryId == 6));
    }

    [Fact]
    public async Task ImportAsync_NoSuggestionAndNoDefault_FailsWithCategoryRequired()
    {
        // Arrange
        _connection.ExpenseCategoryId = null;
        var notification = Notification(BankTransactionDirection.Outgoing, 10m);

        // Act
        var result = await _sut.ImportAsync(_connection, notification, null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().Contain(DomainErrors.Bank.CategoryRequired);
        _expenses.DidNotReceive().Create(Arg.Any<Expense>());
    }

    [Fact]
    public async Task ImportAsync_ExplicitCategory_DoesNotAskTheSuggester()
    {
        // Arrange
        var notification = Notification(BankTransactionDirection.Outgoing, 10m);
        _suggester.SuggestAsync(notification, Arg.Any<CancellationToken>()).Returns(new BankCategorySuggestion(1, "Groceries"));

        // Act
        await _sut.ImportAsync(_connection, notification, 9, CancellationToken.None);

        // Assert
        _expenses.Received(1).Create(Arg.Is<Expense>(e => e.CategoryId == 9));
        await _suggester.DidNotReceive().SuggestAsync(Arg.Any<BankNotification>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ImportAsync_ExplicitCategory_OverridesDefault()
    {
        // Arrange
        var notification = Notification(BankTransactionDirection.Outgoing, 10m);

        // Act
        await _sut.ImportAsync(_connection, notification, 9, CancellationToken.None);

        // Assert
        _expenses.Received(1).Create(Arg.Is<Expense>(e => e.CategoryId == 9));
    }

    [Fact]
    public async Task ImportAsync_CurrencyDiffers_FailsWithoutChanges()
    {
        // Arrange
        var notification = Notification(BankTransactionDirection.Outgoing, 10m, "USD");

        // Act
        var result = await _sut.ImportAsync(_connection, notification, null, CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.CurrencyMismatch);
        _expenses.DidNotReceive().Create(Arg.Any<Expense>());
        _capital.Balance.Should().Be(1000m);
        notification.ImportStatus.Should().Be(BankImportStatus.Pending);
    }

    [Fact]
    public async Task ImportAsync_NoCapitalLinked_Fails()
    {
        // Arrange
        _connection.CapitalId = null;

        // Act
        var result = await _sut.ImportAsync(_connection, Notification(BankTransactionDirection.Outgoing, 10m), null, CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.CapitalNotLinked);
    }

    [Fact]
    public async Task ImportAsync_NoCategory_Fails()
    {
        // Arrange
        _connection.ExpenseCategoryId = null;

        // Act
        var result = await _sut.ImportAsync(_connection, Notification(BankTransactionDirection.Outgoing, 10m), null, CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.CategoryRequired);
    }

    [Fact]
    public async Task ImportAsync_SavingsOnlyCapitalAndExpense_Fails()
    {
        // Arrange
        _capital.OnlyForSavings = true;

        // Act
        var result = await _sut.ImportAsync(_connection, Notification(BankTransactionDirection.Outgoing, 10m), null, CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Capital.ForSavingsOnly);
    }

    [Fact]
    public async Task ImportAsync_AlreadyImported_Fails()
    {
        // Arrange
        var notification = Notification(BankTransactionDirection.Outgoing, 10m);
        notification.ImportStatus = BankImportStatus.Imported;

        // Act
        var result = await _sut.ImportAsync(_connection, notification, null, CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.NotPending);
        _expenses.DidNotReceive().Create(Arg.Any<Expense>());
    }

    [Fact]
    public async Task ImportAsync_RuleMatchesTheCounterparty_BecomesATransferInsteadOfAnIncome()
    {
        // Arrange
        ReturnRules(new BankRule { Counterparty = "maksym", Direction = BankTransactionDirection.Incoming, CapitalId = 9 });
        var notification = Notification(BankTransactionDirection.Incoming, 30000m, counterparty: "Vasylyshyn Maksym");

        // Act
        var result = await _sut.ImportAsync(_connection, notification, null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await _transfers.Received(1).ImportAsync(_connection, notification, 9, null, Arg.Any<CancellationToken>());
        _incomes.DidNotReceive().Create(Arg.Any<Income>());
        _capital.Balance.Should().Be(1000m);
    }

    [Fact]
    public async Task ImportAsync_RuleMatchesThePurposeText_BecomesATransfer()
    {
        // Arrange
        ReturnRules(new BankRule { Counterparty = "salary card", Direction = BankTransactionDirection.Incoming, CapitalId = 9 });
        var notification = Notification(BankTransactionDirection.Incoming, 100m, counterparty: "Someone", purpose: "From my SALARY CARD");

        // Act
        await _sut.ImportAsync(_connection, notification, null, CancellationToken.None);

        // Assert
        await _transfers.Received(1).ImportAsync(_connection, notification, 9, null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ImportAsync_RuleForTheOtherDirection_IsIgnored()
    {
        // Arrange
        ReturnRules(new BankRule { Counterparty = "Silpo", Direction = BankTransactionDirection.Incoming, CapitalId = 9 });
        var notification = Notification(BankTransactionDirection.Outgoing, 150m);

        // Act
        var result = await _sut.ImportAsync(_connection, notification, null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await _transfers.DidNotReceive().ImportAsync(Arg.Any<BankConnection>(), Arg.Any<BankNotification>(), Arg.Any<int>(), Arg.Any<decimal?>(), Arg.Any<CancellationToken>());
        _expenses.Received(1).Create(Arg.Any<Expense>());
    }

    [Fact]
    public async Task ImportAsync_RuleCannotBeApplied_FallsBackToTheNormalImport()
    {
        // Arrange
        ReturnRules(new BankRule { Counterparty = "Silpo", Direction = BankTransactionDirection.Outgoing, CapitalId = 9 });
        _transfers
            .ImportAsync(Arg.Any<BankConnection>(), Arg.Any<BankNotification>(), Arg.Any<int>(), Arg.Any<decimal?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure(DomainErrors.Bank.OtherAmountRequired));
        var notification = Notification(BankTransactionDirection.Outgoing, 150m);

        // Act
        var result = await _sut.ImportAsync(_connection, notification, null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _expenses.Received(1).Create(Arg.Is<Expense>(e => e.Amount == 150m));
        notification.ImportStatus.Should().Be(BankImportStatus.Imported);
    }

    [Fact]
    public async Task ImportAsync_NoRules_NeverTouchesTheTransferImporter()
    {
        // Act
        await _sut.ImportAsync(_connection, Notification(BankTransactionDirection.Incoming, 50m), null, CancellationToken.None);

        // Assert
        await _transfers.DidNotReceive().ImportAsync(Arg.Any<BankConnection>(), Arg.Any<BankNotification>(), Arg.Any<int>(), Arg.Any<decimal?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ImportAsync_SeveralNotificationsOfOneUser_LoadTheRulesOnce()
    {
        // Act
        await _sut.ImportAsync(_connection, Notification(BankTransactionDirection.Incoming, 50m), null, CancellationToken.None);
        await _sut.ImportAsync(_connection, Notification(BankTransactionDirection.Incoming, 60m), null, CancellationToken.None);

        // Assert
        await _rules.Received(1).GetByUserAsync("owner", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ImportAsync_CategoryRule_UsesTheRuleCategoryAheadOfTheSuggestion()
    {
        // Arrange
        ReturnRules(new BankRule { Counterparty = "silpo", Direction = BankTransactionDirection.Outgoing, Action = BankRuleAction.Category, CategoryId = 9 });
        _categories.GetAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>()).Returns(new Category(9) { Name = "Groceries", Type = CategoryType.Expenses });
        _suggester.SuggestAsync(Arg.Any<BankNotification>(), Arg.Any<CancellationToken>()).Returns(new BankCategorySuggestion(4, "Other"));

        // Act
        var result = await _sut.ImportAsync(_connection, Notification(BankTransactionDirection.Outgoing, 150m), null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _expenses.Received(1).Create(Arg.Is<Expense>(e => e.CategoryId == 9));
        await _transfers.DidNotReceive().ImportAsync(Arg.Any<BankConnection>(), Arg.Any<BankNotification>(), Arg.Any<int>(), Arg.Any<decimal?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ImportAsync_CategoryRuleOfTheWrongType_FallsBackToTheNormalCategoryOrder()
    {
        // Arrange
        ReturnRules(new BankRule { Counterparty = "silpo", Direction = BankTransactionDirection.Outgoing, Action = BankRuleAction.Category, CategoryId = 9 });
        _categories.GetAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>()).Returns(new Category(9) { Name = "Salary", Type = CategoryType.Incomes });
        _suggester.SuggestAsync(Arg.Any<BankNotification>(), Arg.Any<CancellationToken>()).Returns(new BankCategorySuggestion(4, "Food"));

        // Act
        var result = await _sut.ImportAsync(_connection, Notification(BankTransactionDirection.Outgoing, 150m), null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _expenses.Received(1).Create(Arg.Is<Expense>(e => e.CategoryId == 4));
    }

    [Fact]
    public async Task ImportAsync_CategoryRuleOfADeletedCategory_FallsBackToTheNormalCategoryOrder()
    {
        // Arrange
        ReturnRules(new BankRule { Counterparty = "silpo", Direction = BankTransactionDirection.Outgoing, Action = BankRuleAction.Category, CategoryId = 9 });
        _categories.GetAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>()).Returns((Category?)null);

        // Act
        var result = await _sut.ImportAsync(_connection, Notification(BankTransactionDirection.Outgoing, 150m), null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _expenses.Received(1).Create(Arg.Is<Expense>(e => e.CategoryId == 5));
    }

    [Fact]
    public async Task ImportAsync_ExplicitCategory_SkipsEveryRule()
    {
        // Arrange
        ReturnRules(new BankRule { Counterparty = "silpo", Direction = BankTransactionDirection.Outgoing, Action = BankRuleAction.OwnAccount, CapitalId = 9 });

        // Act
        var result = await _sut.ImportAsync(_connection, Notification(BankTransactionDirection.Outgoing, 150m), 3, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _expenses.Received(1).Create(Arg.Is<Expense>(e => e.CategoryId == 3));
        await _transfers.DidNotReceive().ImportAsync(Arg.Any<BankConnection>(), Arg.Any<BankNotification>(), Arg.Any<int>(), Arg.Any<decimal?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ImportAsync_CategoryRuleOnSeveralRows_ChecksTheCategoryOnce()
    {
        // Arrange
        ReturnRules(new BankRule { Counterparty = "silpo", Direction = BankTransactionDirection.Outgoing, Action = BankRuleAction.Category, CategoryId = 9 });
        _categories.GetAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>()).Returns(new Category(9) { Name = "Groceries", Type = CategoryType.Expenses });

        // Act
        await _sut.ImportAsync(_connection, Notification(BankTransactionDirection.Outgoing, 10m), null, CancellationToken.None);
        await _sut.ImportAsync(_connection, Notification(BankTransactionDirection.Outgoing, 20m), null, CancellationToken.None);

        // Assert
        await _categories.Received(1).GetAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>());
        _expenses.Received(2).Create(Arg.Is<Expense>(e => e.CategoryId == 9));
    }

    [Fact]
    public async Task ImportAsync_DebtRule_RecordsTheRowAsADebtInsteadOfAnExpense()
    {
        // Arrange
        ReturnRules(new BankRule { Counterparty = "silpo", Direction = BankTransactionDirection.Outgoing, Action = BankRuleAction.Debt });
        var notification = Notification(BankTransactionDirection.Outgoing, 150m);

        // Act
        var result = await _sut.ImportAsync(_connection, notification, null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await _debts.Received(1).ImportAsync(_connection, notification, Arg.Any<CancellationToken>());
        _expenses.DidNotReceive().Create(Arg.Any<Expense>());
        _capital.Balance.Should().Be(1000m);
    }

    [Fact]
    public async Task ImportAsync_DebtRuleThatCannotBeApplied_FallsBackToAnExpense()
    {
        // Arrange
        ReturnRules(new BankRule { Counterparty = "silpo", Direction = BankTransactionDirection.Outgoing, Action = BankRuleAction.Debt });
        _debts
            .ImportAsync(Arg.Any<BankConnection>(), Arg.Any<BankNotification>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure(DomainErrors.Bank.CurrencyMismatch));

        // Act
        var result = await _sut.ImportAsync(_connection, Notification(BankTransactionDirection.Outgoing, 150m), null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _expenses.Received(1).Create(Arg.Is<Expense>(e => e.Amount == 150m));
        _capital.Balance.Should().Be(850m);
    }

    [Fact]
    public async Task ImportAsync_DebtRuleOfTheOtherDirection_IsIgnored()
    {
        // Arrange
        ReturnRules(new BankRule { Counterparty = "silpo", Direction = BankTransactionDirection.Incoming, Action = BankRuleAction.Debt });

        // Act
        await _sut.ImportAsync(_connection, Notification(BankTransactionDirection.Outgoing, 150m), null, CancellationToken.None);

        // Assert
        await _debts.DidNotReceive().ImportAsync(Arg.Any<BankConnection>(), Arg.Any<BankNotification>(), Arg.Any<CancellationToken>());
        _expenses.Received(1).Create(Arg.Any<Expense>());
    }

    [Fact]
    public async Task ImportAsync_ExplicitCategory_SkipsTheDebtRule()
    {
        // Arrange
        ReturnRules(new BankRule { Counterparty = "silpo", Direction = BankTransactionDirection.Outgoing, Action = BankRuleAction.Debt });

        // Act
        await _sut.ImportAsync(_connection, Notification(BankTransactionDirection.Outgoing, 150m), 3, CancellationToken.None);

        // Assert
        await _debts.DidNotReceive().ImportAsync(Arg.Any<BankConnection>(), Arg.Any<BankNotification>(), Arg.Any<CancellationToken>());
        _expenses.Received(1).Create(Arg.Is<Expense>(e => e.CategoryId == 3));
    }

    private void ReturnRules(params BankRule[] rules)
        => _rules.GetByUserAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(rules.ToList());

    private static BankNotification Notification(
        BankTransactionDirection direction,
        decimal amount,
        string currency = "UAH",
        DateTimeOffset? createdAt = null,
        string counterparty = "Silpo",
        string purpose = "Groceries")
        => new()
        {
            CreatedAt = createdAt ?? default,
            Kind = BankNotificationKind.Transaction,
            Direction = direction,
            Amount = amount,
            Currency = currency,
            Counterparty = counterparty,
            Purpose = purpose,
            ExternalId = "tx-1",
            OccurredAt = new DateTimeOffset(2026, 11, 26, 10, 0, 0, TimeSpan.Zero),
            ImportStatus = BankImportStatus.Pending,
            CreatedBy = "owner"
        };
}
