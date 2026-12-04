using Deed.Application.BankNotifications.Import;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.BankNotifications;

public sealed class BankDebtImporterTests
{
    private readonly ICapitalRepository _capitals = Substitute.For<ICapitalRepository>();
    private readonly IExpenseRepository _expenses = Substitute.For<IExpenseRepository>();
    private readonly IIncomeRepository _incomes = Substitute.For<IIncomeRepository>();
    private readonly IDebtRepository _debts = Substitute.For<IDebtRepository>();
    private readonly BankDebtImporter _sut;

    private readonly Capital _bank = new(1) { Name = "Mono", Balance = 1000m, Currency = CurrencyType.UAH, IsManaged = true };
    private readonly BankConnection _connection = new(7) { EncryptedToken = "enc", AccountIban = "UA1", CapitalId = 1 };

    public BankDebtImporterTests()
    {
        _capitals.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(_bank);
        _sut = new BankDebtImporter(_capitals, new BankCountedRecordRemover(_expenses, _incomes), _debts);
    }

    [Fact]
    public async Task ImportAsync_PendingOutgoing_CreatesALentDebtAndTakesTheMoneyFromTheBankCapital()
    {
        // Arrange
        var notification = Notification(BankTransactionDirection.Outgoing, 400m);

        // Act
        var result = await _sut.ImportAsync(_connection, notification, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _debts.Received(1).Create(Arg.Is<Debt>(d =>
            d.Direction == DebtDirection.Lent && d.Amount == 400m && d.Currency == CurrencyType.UAH
            && d.Source == "Me" && d.Recipient == "Ivan Petrenko" && d.Item == "Ivan Petrenko"
            && d.CapitalId == 1 && d.BankExternalId == "tx-1" && d.CreatedBy == "owner" && d.Note == "Birthday loan" && !d.IsPaid));
        _bank.Balance.Should().Be(600m);
        notification.ImportStatus.Should().Be(BankImportStatus.Imported);
        _expenses.DidNotReceive().Create(Arg.Any<Expense>());
    }

    [Fact]
    public async Task ImportAsync_PendingIncoming_CreatesABorrowedDebtAndAddsTheMoneyToTheBankCapital()
    {
        // Arrange
        var notification = Notification(BankTransactionDirection.Incoming, 250m);

        // Act
        var result = await _sut.ImportAsync(_connection, notification, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _debts.Received(1).Create(Arg.Is<Debt>(d => d.Direction == DebtDirection.Borrowed && d.Source == "Ivan Petrenko" && d.Recipient == "Me" && d.Amount == 250m));
        _bank.Balance.Should().Be(1250m);
    }

    [Fact]
    public async Task ImportAsync_AlreadyImportedExpense_ReplacesItWithTheDebtAndKeepsTheBankBalance()
    {
        // Arrange
        var notification = Notification(BankTransactionDirection.Outgoing, 400m, BankImportStatus.Imported);
        var expense = new Expense(5) { Amount = 400m, PaymentDate = DateTimeOffset.UtcNow, CapitalId = 1, CategoryId = 3, BankExternalId = "tx-1", CreatedBy = "owner" };
        _bank.Balance = 600m;
        _expenses.GetAllAsync(Arg.Any<ISpecification<Expense>>(), Arg.Any<CancellationToken>()).Returns(new List<Expense> { expense });

        // Act
        var result = await _sut.ImportAsync(_connection, notification, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _expenses.Received(1).Delete(expense);
        _debts.Received(1).Create(Arg.Is<Debt>(d => d.Direction == DebtDirection.Lent && d.Amount == 400m));
        _bank.Balance.Should().Be(600m);
    }

    [Fact]
    public async Task ImportAsync_AlreadyImportedIncome_ReplacesItWithTheDebtAndKeepsTheBankBalance()
    {
        // Arrange
        var notification = Notification(BankTransactionDirection.Incoming, 250m, BankImportStatus.Imported);
        var income = new Income(5) { Amount = 250m, PaymentDate = DateTimeOffset.UtcNow, CapitalId = 1, CategoryId = 3, BankExternalId = "tx-1", CreatedBy = "owner" };
        _bank.Balance = 1250m;
        _incomes.GetAllAsync(Arg.Any<ISpecification<Income>>(), Arg.Any<CancellationToken>()).Returns(new List<Income> { income });

        // Act
        var result = await _sut.ImportAsync(_connection, notification, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _incomes.Received(1).Delete(income);
        _bank.Balance.Should().Be(1250m);
    }

    [Fact]
    public async Task ImportAsync_ImportedRowWithoutARecord_IsRejectedAndNothingChanges()
    {
        // Arrange
        var notification = Notification(BankTransactionDirection.Outgoing, 400m, BankImportStatus.Imported);
        _bank.Balance = 600m;

        // Act
        var result = await _sut.ImportAsync(_connection, notification, CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.NotConvertible);
        _debts.DidNotReceive().Create(Arg.Any<Debt>());
        _bank.Balance.Should().Be(600m);
        notification.ImportStatus.Should().Be(BankImportStatus.Imported);
    }

    [Fact]
    public async Task ImportAsync_NoCounterparty_UsesAPlaceholderName()
    {
        // Arrange
        var notification = Notification(BankTransactionDirection.Outgoing, 10m);
        notification.Counterparty = null;
        notification.Purpose = null;

        // Act
        await _sut.ImportAsync(_connection, notification, CancellationToken.None);

        // Assert
        _debts.Received(1).Create(Arg.Is<Debt>(d => d.Item == "Unknown" && d.Recipient == "Unknown" && d.Note == null));
    }

    [Fact]
    public async Task ImportAsync_LongCounterpartyAndNote_AreTruncatedToTheColumnSizes()
    {
        // Arrange
        var notification = Notification(BankTransactionDirection.Outgoing, 10m);
        notification.Counterparty = new string('a', 200);
        notification.Purpose = new string('b', 700);

        // Act
        await _sut.ImportAsync(_connection, notification, CancellationToken.None);

        // Assert
        _debts.Received(1).Create(Arg.Is<Debt>(d => d.Item.Length == 64 && d.Recipient.Length == 128 && d.Note!.Length == 512));
    }

    [Fact]
    public async Task ImportAsync_OutgoingFromASavingsOnlyCapital_IsRejected()
    {
        // Arrange
        _bank.OnlyForSavings = true;

        // Act
        var result = await _sut.ImportAsync(_connection, Notification(BankTransactionDirection.Outgoing, 10m), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Capital.ForSavingsOnly);
        _debts.DidNotReceive().Create(Arg.Any<Debt>());
        _bank.Balance.Should().Be(1000m);
    }

    [Fact]
    public async Task ImportAsync_TransactionCurrencyDiffersFromTheBankCapital_IsRejected()
    {
        // Act
        var result = await _sut.ImportAsync(_connection, Notification(BankTransactionDirection.Outgoing, 10m, currency: "USD"), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.CurrencyMismatch);
        _debts.DidNotReceive().Create(Arg.Any<Debt>());
    }

    [Theory]
    [InlineData(BankImportStatus.Dismissed)]
    [InlineData(BankImportStatus.None)]
    public async Task ImportAsync_RowThatIsNotPendingOrImported_IsRejected(BankImportStatus status)
    {
        // Act
        var result = await _sut.ImportAsync(_connection, Notification(BankTransactionDirection.Outgoing, 10m, status), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.NotPending);
    }

    [Fact]
    public async Task ImportAsync_ConnectionWithoutCapital_IsRejected()
    {
        // Arrange
        _connection.CapitalId = null;

        // Act
        var result = await _sut.ImportAsync(_connection, Notification(BankTransactionDirection.Outgoing, 10m), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.CapitalNotLinked);
    }

    [Fact]
    public async Task ImportAsync_CapitalOfAnotherUser_IsNotFound()
    {
        // Arrange
        _capitals.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns((Capital?)null);

        // Act
        var result = await _sut.ImportAsync(_connection, Notification(BankTransactionDirection.Outgoing, 10m), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.General.NotFound("capital"));
        _debts.DidNotReceive().Create(Arg.Any<Debt>());
    }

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
            Counterparty = "Ivan Petrenko",
            Purpose = "Birthday loan",
            ExternalId = "tx-1",
            OccurredAt = new DateTimeOffset(2026, 11, 26, 10, 0, 0, TimeSpan.Zero),
            ImportStatus = status,
            CreatedBy = "owner"
        };
}
