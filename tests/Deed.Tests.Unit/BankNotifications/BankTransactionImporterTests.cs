using Deed.Application.Abstractions.Settings;
using Deed.Application.BankNotifications.Import;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using FluentAssertions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Deed.Tests.Unit.BankNotifications;

public sealed class BankTransactionImporterTests
{
    private readonly ICapitalRepository _capitals = Substitute.For<ICapitalRepository>();
    private readonly IExpenseRepository _expenses = Substitute.For<IExpenseRepository>();
    private readonly IIncomeRepository _incomes = Substitute.For<IIncomeRepository>();
    private readonly IBankCategorySuggester _suggester = Substitute.For<IBankCategorySuggester>();
    private readonly ITransferRepository _transfers = Substitute.For<ITransferRepository>();
    private readonly IOwnTransferMatcher _matcher = Substitute.For<IOwnTransferMatcher>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
    private readonly BankTransactionImporter _sut;
    private static readonly DateTimeOffset Now = new(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);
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

        _clock.UtcNow.Returns(Now);

        _sut = new BankTransactionImporter(_capitals, _expenses, _incomes, _suggester, _transfers, _matcher, _clock, Options.Create(new OwnTransferSettings()));
    }

    [Fact]
    public async Task ImportAsync_UnmanagedCapital_DoesNotLookForTransfers()
    {
        // Arrange
        var notification = Notification(BankTransactionDirection.Outgoing, 10m);

        // Act
        await _sut.ImportAsync(_connection, notification, null, CancellationToken.None);

        // Assert
        await _matcher.DidNotReceive().FindAsync(Arg.Any<Capital>(), Arg.Any<BankNotification>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ImportAsync_ManagedOutgoingWithCounterpart_CreatesOneTransferAndNoExpense()
    {
        // Arrange
        _capital.IsManaged = true;
        var destination = new Capital(2) { Name = "Mono", Balance = 50m, Currency = CurrencyType.UAH, IsManaged = true };
        var outgoing = Notification(BankTransactionDirection.Outgoing, 100m);
        var incoming = Notification(BankTransactionDirection.Incoming, 100m);
        ReturnMatch(destination, incoming);

        // Act
        var result = await _sut.ImportAsync(_connection, outgoing, null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _transfers.Received(1).Create(Arg.Is<Transfer>(t =>
            t.SourceCapitalId == 1 && t.DestinationCapitalId == 2 && t.Amount == 100m && t.DestinationAmount == 100m && t.CreatedBy == "owner"));
        _expenses.DidNotReceive().Create(Arg.Any<Expense>());
        _incomes.DidNotReceive().Create(Arg.Any<Income>());
        _capital.Balance.Should().Be(900m);
        destination.Balance.Should().Be(150m);
        outgoing.ImportStatus.Should().Be(BankImportStatus.Imported);
        incoming.ImportStatus.Should().Be(BankImportStatus.Imported);
    }

    [Fact]
    public async Task ImportAsync_ManagedIncomingWithCounterpart_CreatesTransferFromTheOtherCapital()
    {
        // Arrange
        _capital.IsManaged = true;
        var source = new Capital(3) { Name = "Privat", Balance = 500m, Currency = CurrencyType.USD, IsManaged = true };
        var incoming = Notification(BankTransactionDirection.Incoming, 4100m);
        var outgoing = Notification(BankTransactionDirection.Outgoing, 100m, "USD");
        ReturnMatch(source, outgoing);

        // Act
        var result = await _sut.ImportAsync(_connection, incoming, null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _transfers.Received(1).Create(Arg.Is<Transfer>(t =>
            t.SourceCapitalId == 3 && t.DestinationCapitalId == 1 && t.Amount == 100m && t.DestinationAmount == 4100m));
        source.Balance.Should().Be(400m);
        _capital.Balance.Should().Be(5100m);
        _incomes.DidNotReceive().Create(Arg.Any<Income>());
    }

    [Fact]
    public async Task ImportAsync_ManagedCounterpartMayArriveWithinHold_LeavesNotificationPending()
    {
        // Arrange
        _capital.IsManaged = true;
        _matcher.FindAsync(_capital, Arg.Any<BankNotification>(), Arg.Any<CancellationToken>()).Returns(new OwnTransferLookup(null, true));
        var notification = Notification(BankTransactionDirection.Incoming, 30000m);

        // Act
        var result = await _sut.ImportAsync(_connection, notification, null, CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.AwaitingCounterpart);
        notification.ImportStatus.Should().Be(BankImportStatus.Pending);
        _incomes.DidNotReceive().Create(Arg.Any<Income>());
        _transfers.DidNotReceive().Create(Arg.Any<Transfer>());
        _capital.Balance.Should().Be(1000m);
    }

    [Fact]
    public async Task ImportAsync_ManagedCounterpartNeverArrivedAfterHold_ImportsAsIncome()
    {
        // Arrange
        _capital.IsManaged = true;
        _matcher.FindAsync(_capital, Arg.Any<BankNotification>(), Arg.Any<CancellationToken>()).Returns(new OwnTransferLookup(null, true));
        var notification = Notification(BankTransactionDirection.Incoming, 30000m, createdAt: Now.AddMinutes(-20));

        // Act
        var result = await _sut.ImportAsync(_connection, notification, null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _incomes.Received(1).Create(Arg.Is<Income>(i => i.Amount == 30000m));
        _transfers.DidNotReceive().Create(Arg.Any<Transfer>());
        _capital.Balance.Should().Be(31000m);
    }

    [Fact]
    public async Task ImportAsync_ManagedWithoutOtherManagedAccount_ImportsSalaryAsIncomeImmediately()
    {
        // Arrange
        _capital.IsManaged = true;
        _matcher.FindAsync(_capital, Arg.Any<BankNotification>(), Arg.Any<CancellationToken>()).Returns(OwnTransferLookup.None);
        var notification = Notification(BankTransactionDirection.Incoming, 30000m);

        // Act
        var result = await _sut.ImportAsync(_connection, notification, null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _incomes.Received(1).Create(Arg.Is<Income>(i => i.Amount == 30000m && i.CategoryId == 6));
        _transfers.DidNotReceive().Create(Arg.Any<Transfer>());
    }

    private void ReturnMatch(Capital counterpartCapital, BankNotification counterpart)
        => _matcher
            .FindAsync(_capital, Arg.Any<BankNotification>(), Arg.Any<CancellationToken>())
            .Returns(new OwnTransferLookup(new OwnTransferMatch(counterpart, counterpartCapital), true));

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

    private static BankNotification Notification(BankTransactionDirection direction, decimal amount, string currency = "UAH", DateTimeOffset? createdAt = null)
        => new()
        {
            CreatedAt = createdAt ?? default,
            Kind = BankNotificationKind.Transaction,
            Direction = direction,
            Amount = amount,
            Currency = currency,
            Counterparty = "Silpo",
            Purpose = "Groceries",
            ExternalId = "tx-1",
            OccurredAt = new DateTimeOffset(2026, 11, 26, 10, 0, 0, TimeSpan.Zero),
            ImportStatus = BankImportStatus.Pending,
            CreatedBy = "owner"
        };
}
