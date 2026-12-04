using Deed.Application.Auth;
using Deed.Application.BankNotifications.Commands.ImportAsCategory;
using Deed.Application.BankNotifications.Import;
using Deed.Application.BankRules;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.BankNotifications;

public sealed class ImportBankNotificationAsCategoryCommandHandlerTests
{
    private readonly IUser _user = Substitute.For<IUser>();
    private readonly IBankNotificationRepository _notifications = Substitute.For<IBankNotificationRepository>();
    private readonly IBankConnectionRepository _connections = Substitute.For<IBankConnectionRepository>();
    private readonly ICategoryRepository _categories = Substitute.For<ICategoryRepository>();
    private readonly IExpenseRepository _expenses = Substitute.For<IExpenseRepository>();
    private readonly IIncomeRepository _incomes = Substitute.For<IIncomeRepository>();
    private readonly IBankTransactionImporter _importer = Substitute.For<IBankTransactionImporter>();
    private readonly IBankRuleRepository _rules = Substitute.For<IBankRuleRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly ImportBankNotificationAsCategoryCommandHandler _sut;

    private readonly BankConnection _connection = new(7) { EncryptedToken = "enc", AccountIban = "UA1", CapitalId = 1 };
    private readonly BankNotification _notification = Row(10, BankTransactionDirection.Outgoing, "Silpo", BankImportStatus.Pending);

    public ImportBankNotificationAsCategoryCommandHandlerTests()
    {
        _user.Id.Returns("owner");
        _notifications.GetAsync(Arg.Any<ISpecification<BankNotification>>(), Arg.Any<CancellationToken>()).Returns(_notification);
        _notifications.GetAllAsync(Arg.Any<ISpecification<BankNotification>>(), Arg.Any<CancellationToken>()).Returns(new List<BankNotification>());
        _connections.GetAsync(Arg.Any<ISpecification<BankConnection>>(), Arg.Any<CancellationToken>()).Returns(_connection);
        _connections.GetAllAsync(Arg.Any<ISpecification<BankConnection>>(), Arg.Any<CancellationToken>()).Returns(new List<BankConnection> { _connection });
        _categories.GetAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>()).Returns(new Category(5) { Name = "Groceries", Type = CategoryType.Expenses });
        _rules.GetByUserAsync("owner", Arg.Any<CancellationToken>()).Returns(new List<BankRule>());
        _importer
            .ImportAsync(Arg.Any<BankConnection>(), Arg.Any<BankNotification>(), Arg.Any<int?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        _sut = new ImportBankNotificationAsCategoryCommandHandler(
            _user, _notifications, _connections, _categories, _expenses, _incomes, _importer,
            new BankRuleManager(_user, _rules, _notifications, _connections), _unitOfWork);
    }

    [Fact]
    public async Task Handle_PendingRow_ImportsItWithTheChosenCategory()
    {
        // Act
        var result = await _sut.Handle(new ImportBankNotificationAsCategoryCommand(10, 5, false, false), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(1);
        await _importer.Received(1).ImportAsync(_connection, _notification, 5, Arg.Any<CancellationToken>());
        _rules.DidNotReceive().Create(Arg.Any<BankRule>());
        _notification.IsRead.Should().BeTrue();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ImportedExpense_ChangesOnlyItsCategory()
    {
        // Arrange
        _notification.ImportStatus = BankImportStatus.Imported;
        var expense = new Expense(3) { Amount = 100m, PaymentDate = DateTimeOffset.UtcNow, CategoryId = 2, CapitalId = 1, BankExternalId = "tx-10", CreatedBy = "owner" };
        _expenses.GetAllAsync(Arg.Any<ISpecification<Expense>>(), Arg.Any<CancellationToken>()).Returns(new List<Expense> { expense });

        // Act
        var result = await _sut.Handle(new ImportBankNotificationAsCategoryCommand(10, 5, false, false), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        expense.CategoryId.Should().Be(5);
        expense.Amount.Should().Be(100m);
        await _importer.DidNotReceive().ImportAsync(Arg.Any<BankConnection>(), Arg.Any<BankNotification>(), Arg.Any<int?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ImportedIncome_ChangesItsCategory()
    {
        // Arrange
        var incoming = Row(11, BankTransactionDirection.Incoming, "John", BankImportStatus.Imported);
        _notifications.GetAsync(Arg.Any<ISpecification<BankNotification>>(), Arg.Any<CancellationToken>()).Returns(incoming);
        _categories.GetAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>()).Returns(new Category(6) { Name = "Gift", Type = CategoryType.Incomes });
        var income = new Income(4) { Amount = 100m, PaymentDate = DateTimeOffset.UtcNow, CategoryId = 2, CapitalId = 1, BankExternalId = "tx-11", CreatedBy = "owner" };
        _incomes.GetAllAsync(Arg.Any<ISpecification<Income>>(), Arg.Any<CancellationToken>()).Returns(new List<Income> { income });

        // Act
        var result = await _sut.Handle(new ImportBankNotificationAsCategoryCommand(11, 6, false, false), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        income.CategoryId.Should().Be(6);
    }

    [Fact]
    public async Task Handle_ImportedRowWithoutARecord_IsRejectedAndSavesNothing()
    {
        // Arrange
        _notification.ImportStatus = BankImportStatus.Imported;

        // Act
        var result = await _sut.Handle(new ImportBankNotificationAsCategoryCommand(10, 5, true, true), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.NotConvertible);
        _rules.DidNotReceive().Create(Arg.Any<BankRule>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CategoryOfTheOtherType_IsRejectedBeforeAnythingChanges()
    {
        // Arrange
        _categories.GetAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>()).Returns(new Category(6) { Name = "Salary", Type = CategoryType.Incomes });

        // Act
        var result = await _sut.Handle(new ImportBankNotificationAsCategoryCommand(10, 6, false, false), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.CategoryTypeMismatch);
        await _importer.DidNotReceive().ImportAsync(Arg.Any<BankConnection>(), Arg.Any<BankNotification>(), Arg.Any<int?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_UnknownCategory_IsNotFound()
    {
        // Arrange
        _categories.GetAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>()).Returns((Category?)null);

        // Act
        var result = await _sut.Handle(new ImportBankNotificationAsCategoryCommand(10, 99, false, false), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RememberRule_SavesACategoryRuleWithoutACapital()
    {
        // Act
        await _sut.Handle(new ImportBankNotificationAsCategoryCommand(10, 5, true, false), CancellationToken.None);

        // Assert
        _rules.Received(1).Create(Arg.Is<BankRule>(r =>
            r.Counterparty == "Silpo" && r.Direction == BankTransactionDirection.Outgoing
            && r.Action == BankRuleAction.Category && r.CategoryId == 5 && r.CapitalId == null));
    }

    [Fact]
    public async Task Handle_RememberRuleThatExists_ReplacesItsOutcomeInsteadOfAddingAnother()
    {
        // Arrange
        var existing = new BankRule(2) { Counterparty = "SILPO", Direction = BankTransactionDirection.Outgoing, Action = BankRuleAction.OwnAccount, CapitalId = 9 };
        _rules.GetByUserAsync("owner", Arg.Any<CancellationToken>()).Returns(new List<BankRule> { existing });

        // Act
        await _sut.Handle(new ImportBankNotificationAsCategoryCommand(10, 5, true, false), CancellationToken.None);

        // Assert
        existing.Action.Should().Be(BankRuleAction.Category);
        existing.CategoryId.Should().Be(5);
        existing.CapitalId.Should().BeNull();
        _rules.DidNotReceive().Create(Arg.Any<BankRule>());
    }

    [Fact]
    public async Task Handle_RememberRuleWithoutACounterparty_FailsBeforeChangingAnything()
    {
        // Arrange
        _notification.Counterparty = " ";

        // Act
        var result = await _sut.Handle(new ImportBankNotificationAsCategoryCommand(10, 5, true, false), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.RuleNeedsCounterparty);
        await _importer.DidNotReceive().ImportAsync(Arg.Any<BankConnection>(), Arg.Any<BankNotification>(), Arg.Any<int?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ConvertPast_AppliesToMatchingRowsOfTheSameDirectionOnly()
    {
        // Arrange
        var pending = Row(11, BankTransactionDirection.Outgoing, "silpo market", BankImportStatus.Pending);
        var imported = Row(12, BankTransactionDirection.Outgoing, "SILPO", BankImportStatus.Imported);
        var otherDirection = Row(13, BankTransactionDirection.Incoming, "Silpo", BankImportStatus.Imported);
        var otherShop = Row(14, BankTransactionDirection.Outgoing, "ATB", BankImportStatus.Pending);
        var dismissed = Row(15, BankTransactionDirection.Outgoing, "Silpo", BankImportStatus.Dismissed);
        var expense = new Expense(3) { Amount = 50m, PaymentDate = DateTimeOffset.UtcNow, CategoryId = 2, CapitalId = 1, BankExternalId = "tx-12", CreatedBy = "owner" };
        _expenses.GetAllAsync(Arg.Any<ISpecification<Expense>>(), Arg.Any<CancellationToken>()).Returns(new List<Expense> { expense });
        _notifications
            .GetAllAsync(Arg.Any<ISpecification<BankNotification>>(), Arg.Any<CancellationToken>())
            .Returns(new List<BankNotification> { _notification, pending, imported, otherDirection, otherShop, dismissed });

        // Act
        var result = await _sut.Handle(new ImportBankNotificationAsCategoryCommand(10, 5, true, true), CancellationToken.None);

        // Assert
        result.Value.Should().Be(3);
        await _importer.Received(1).ImportAsync(_connection, pending, 5, Arg.Any<CancellationToken>());
        await _importer.DidNotReceive().ImportAsync(_connection, otherShop, Arg.Any<int?>(), Arg.Any<CancellationToken>());
        await _importer.DidNotReceive().ImportAsync(_connection, dismissed, Arg.Any<int?>(), Arg.Any<CancellationToken>());
        expense.CategoryId.Should().Be(5);
    }

    [Fact]
    public async Task Handle_DismissedRow_IsRejected()
    {
        // Arrange
        _notification.ImportStatus = BankImportStatus.Dismissed;

        // Act
        var result = await _sut.Handle(new ImportBankNotificationAsCategoryCommand(10, 5, false, false), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.NotPending);
    }

    [Fact]
    public async Task Handle_NotificationOfAnotherUser_IsNotFound()
    {
        // Arrange
        _notifications.GetAsync(Arg.Any<ISpecification<BankNotification>>(), Arg.Any<CancellationToken>()).Returns((BankNotification?)null);

        // Act
        var result = await _sut.Handle(new ImportBankNotificationAsCategoryCommand(99, 5, false, false), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private static BankNotification Row(
        int id,
        BankTransactionDirection direction,
        string counterparty,
        BankImportStatus status)
        => new(id)
        {
            Kind = BankNotificationKind.Transaction,
            Direction = direction,
            Amount = 100m,
            Currency = "UAH",
            Counterparty = counterparty,
            ExternalId = $"tx-{id}",
            ImportStatus = status,
            BankConnectionId = 7,
            CreatedBy = "owner"
        };
}
