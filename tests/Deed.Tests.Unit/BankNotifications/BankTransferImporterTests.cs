using Deed.Application.BankNotifications.Import;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.BankNotifications;

public sealed class BankTransferImporterTests
{
    private readonly ICapitalRepository _capitals = Substitute.For<ICapitalRepository>();
    private readonly IExpenseRepository _expenses = Substitute.For<IExpenseRepository>();
    private readonly IIncomeRepository _incomes = Substitute.For<IIncomeRepository>();
    private readonly ITransferRepository _transfers = Substitute.For<ITransferRepository>();
    private readonly BankTransferImporter _sut;

    private readonly Capital _bank = new(1) { Name = "Mono", Balance = 1000m, Currency = CurrencyType.UAH, IsManaged = true };
    private readonly Capital _salary = new(2) { Name = "Privat salary", Balance = 30000m, Currency = CurrencyType.UAH };
    private readonly BankConnection _connection = new(7) { EncryptedToken = "enc", AccountIban = "UA1", CapitalId = 1 };

    public BankTransferImporterTests()
    {
        ReturnCapitals(_bank, _salary);
        _sut = new BankTransferImporter(_capitals, new BankCountedRecordRemover(_expenses, _incomes), _transfers);
    }

    [Fact]
    public async Task ImportAsync_PendingIncoming_MovesMoneyFromTheOtherCapitalToTheBankCapital()
    {
        // Arrange
        var notification = Notification(BankTransactionDirection.Incoming, 30000m);

        // Act
        var result = await _sut.ImportAsync(_connection, notification, 2, null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _transfers.Received(1).Create(Arg.Is<Transfer>(t =>
            t.SourceCapitalId == 2 && t.DestinationCapitalId == 1 && t.Amount == 30000m && t.DestinationAmount == 30000m
            && t.BankExternalId == "tx-1" && t.CreatedBy == "owner"));
        _salary.Balance.Should().Be(0m);
        _bank.Balance.Should().Be(31000m);
        notification.ImportStatus.Should().Be(BankImportStatus.Imported);
        _incomes.DidNotReceive().Create(Arg.Any<Income>());
    }

    [Fact]
    public async Task ImportAsync_PendingOutgoing_MovesMoneyFromTheBankCapitalToTheOtherCapital()
    {
        // Arrange
        var notification = Notification(BankTransactionDirection.Outgoing, 400m);

        // Act
        var result = await _sut.ImportAsync(_connection, notification, 2, null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _transfers.Received(1).Create(Arg.Is<Transfer>(t => t.SourceCapitalId == 1 && t.DestinationCapitalId == 2 && t.Amount == 400m && t.DestinationAmount == 400m));
        _bank.Balance.Should().Be(600m);
        _salary.Balance.Should().Be(30400m);
    }

    [Fact]
    public async Task ImportAsync_AlreadyImportedIncome_ReplacesItWithTheTransferAndKeepsTheBankBalance()
    {
        // Arrange
        var notification = Notification(BankTransactionDirection.Incoming, 30000m, BankImportStatus.Imported);
        var income = new Income(5) { Amount = 30000m, PaymentDate = DateTimeOffset.UtcNow, CapitalId = 1, CategoryId = 3, BankExternalId = "tx-1", CreatedBy = "owner" };
        _bank.Balance = 31000m;
        _incomes.GetAllAsync(Arg.Any<ISpecification<Income>>(), Arg.Any<CancellationToken>()).Returns(new List<Income> { income });

        // Act
        var result = await _sut.ImportAsync(_connection, notification, 2, null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _incomes.Received(1).Delete(income);
        _bank.Balance.Should().Be(31000m);
        _salary.Balance.Should().Be(0m);
        _transfers.Received(1).Create(Arg.Is<Transfer>(t => t.BankExternalId == "tx-1"));
    }

    [Fact]
    public async Task ImportAsync_AlreadyImportedExpense_ReplacesItWithTheTransfer()
    {
        // Arrange
        var notification = Notification(BankTransactionDirection.Outgoing, 400m, BankImportStatus.Imported);
        var expense = new Expense(5) { Amount = 400m, PaymentDate = DateTimeOffset.UtcNow, CapitalId = 1, CategoryId = 3, BankExternalId = "tx-1", CreatedBy = "owner" };
        _bank.Balance = 600m;
        _expenses.GetAllAsync(Arg.Any<ISpecification<Expense>>(), Arg.Any<CancellationToken>()).Returns(new List<Expense> { expense });

        // Act
        var result = await _sut.ImportAsync(_connection, notification, 2, null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _expenses.Received(1).Delete(expense);
        _bank.Balance.Should().Be(600m);
        _salary.Balance.Should().Be(30400m);
    }

    [Fact]
    public async Task ImportAsync_ImportedWithoutACountedRecord_IsRejectedAndChangesNothing()
    {
        // Arrange
        var notification = Notification(BankTransactionDirection.Incoming, 30000m, BankImportStatus.Imported);

        // Act
        var result = await _sut.ImportAsync(_connection, notification, 2, null, CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.NotConvertible);
        _bank.Balance.Should().Be(1000m);
        _salary.Balance.Should().Be(30000m);
        _transfers.DidNotReceive().Create(Arg.Any<Transfer>());
    }

    [Fact]
    public async Task ImportAsync_OtherCapitalInAnotherCurrency_NeedsTheAmountYouTyped()
    {
        // Arrange
        _salary.Currency = CurrencyType.USD;
        var notification = Notification(BankTransactionDirection.Incoming, 4100m);

        // Act
        var missing = await _sut.ImportAsync(_connection, notification, 2, null, CancellationToken.None);

        // Assert
        missing.Errors.Should().Contain(DomainErrors.Bank.OtherAmountRequired);
        _transfers.DidNotReceive().Create(Arg.Any<Transfer>());

        ReturnCapitals(_bank, _salary);

        // Act
        var typed = await _sut.ImportAsync(_connection, notification, 2, 100m, CancellationToken.None);

        // Assert
        typed.IsSuccess.Should().BeTrue();
        _transfers.Received(1).Create(Arg.Is<Transfer>(t => t.Amount == 100m && t.DestinationAmount == 4100m && t.SourceCapitalId == 2));
        _salary.Balance.Should().Be(29900m);
        _bank.Balance.Should().Be(5100m);
    }

    [Fact]
    public async Task ImportAsync_SameCurrencyWithATypedAmount_UsesTheTypedAmountForTheOtherSide()
    {
        // Arrange
        var notification = Notification(BankTransactionDirection.Incoming, 30000m);

        // Act
        var result = await _sut.ImportAsync(_connection, notification, 2, 30500m, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _transfers.Received(1).Create(Arg.Is<Transfer>(t => t.Amount == 30500m && t.DestinationAmount == 30000m));
        _salary.Balance.Should().Be(-500m);
    }

    [Fact]
    public async Task ImportAsync_OtherCapitalIsManaged_IsRejected()
    {
        // Arrange
        _salary.IsManaged = true;

        // Act
        var result = await _sut.ImportAsync(_connection, Notification(BankTransactionDirection.Incoming, 10m), 2, null, CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Capital.Managed);
        _transfers.DidNotReceive().Create(Arg.Any<Transfer>());
    }

    [Fact]
    public async Task ImportAsync_OtherCapitalMissingOrNotOwned_IsNotFound()
    {
        // Arrange
        _capitals.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(_bank, (Capital?)null);

        // Act
        var result = await _sut.ImportAsync(_connection, Notification(BankTransactionDirection.Incoming, 10m), 99, null, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        _transfers.DidNotReceive().Create(Arg.Any<Transfer>());
        _bank.Balance.Should().Be(1000m);
    }

    [Fact]
    public async Task ImportAsync_SameCapitalOnBothSides_IsRejected()
    {
        // Act
        var result = await _sut.ImportAsync(_connection, Notification(BankTransactionDirection.Incoming, 10m), 1, null, CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.HttpClient.InvalidOperation);
    }

    [Fact]
    public async Task ImportAsync_SavingsOnlyCapitalCannotSend_IsRejected()
    {
        // Arrange
        _salary.OnlyForSavings = true;

        // Act
        var result = await _sut.ImportAsync(_connection, Notification(BankTransactionDirection.Incoming, 10m), 2, null, CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Capital.ForSavingsOnly);
        _salary.Balance.Should().Be(30000m);
    }

    [Fact]
    public async Task ImportAsync_TransactionCurrencyDiffersFromTheBankCapital_IsRejected()
    {
        // Act
        var result = await _sut.ImportAsync(_connection, Notification(BankTransactionDirection.Incoming, 10m, currency: "USD"), 2, null, CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.CurrencyMismatch);
    }

    [Theory]
    [InlineData(BankImportStatus.Dismissed)]
    [InlineData(BankImportStatus.None)]
    public async Task ImportAsync_RowThatIsNotPendingOrImported_IsRejected(BankImportStatus status)
    {
        // Act
        var result = await _sut.ImportAsync(_connection, Notification(BankTransactionDirection.Incoming, 10m, status), 2, null, CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.NotPending);
    }

    [Fact]
    public async Task ImportAsync_ConnectionWithoutCapital_IsRejected()
    {
        // Arrange
        _connection.CapitalId = null;

        // Act
        var result = await _sut.ImportAsync(_connection, Notification(BankTransactionDirection.Incoming, 10m), 2, null, CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.CapitalNotLinked);
    }

    [Fact]
    public async Task ImportAsync_NonPositiveTypedAmount_IsRejected()
    {
        // Act
        var result = await _sut.ImportAsync(_connection, Notification(BankTransactionDirection.Incoming, 10m), 2, 0m, CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.OtherAmountRequired);
        _transfers.DidNotReceive().Create(Arg.Any<Transfer>());
    }

    private void ReturnCapitals(
        Capital first,
        Capital second)
        => _capitals.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(first, second);

    private static BankNotification Notification(
        BankTransactionDirection direction,
        decimal amount,
        BankImportStatus status = BankImportStatus.Pending,
        string currency = "UAH")
        => new()
        {
            Kind = BankNotificationKind.Transaction,
            Direction = direction,
            Amount = amount,
            Currency = currency,
            Counterparty = "Vasylyshyn Maksym",
            ExternalId = "tx-1",
            OccurredAt = new DateTimeOffset(2026, 11, 26, 10, 0, 0, TimeSpan.Zero),
            ImportStatus = status,
            CreatedBy = "owner"
        };
}
