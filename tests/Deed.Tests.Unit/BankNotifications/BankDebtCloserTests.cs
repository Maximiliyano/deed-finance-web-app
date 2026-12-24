using Deed.Application.BankNotifications.Import;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.BankNotifications;

public sealed class BankDebtCloserTests
{
    private readonly IExpenseRepository _expenses = Substitute.For<IExpenseRepository>();
    private readonly IIncomeRepository _incomes = Substitute.For<IIncomeRepository>();
    private readonly BankDebtCloser _sut;
    private readonly Capital _capital = new(1) { Name = "Mono", Balance = 5000m, Currency = CurrencyType.UAH, IsManaged = true };

    public BankDebtCloserTests()
    {
        _sut = new BankDebtCloser(new BankCountedRecords(_expenses, _incomes));
    }

    [Fact]
    public async Task RepayAsync_PartialAmount_ReducesTheDebtAndKeepsItOpen()
    {
        // Arrange
        var debt = Debt(DebtDirection.Lent, 300m);
        var notification = Notification(BankTransactionDirection.Incoming, 100m);

        // Act
        var result = await _sut.RepayAsync(notification, _capital, debt, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        debt.RepaidAmount.Should().Be(100m);
        debt.IsPaid.Should().BeFalse();
        debt.RepaidByExternalId.Should().Be("tx-1");
        _capital.Balance.Should().Be(5100m);
        notification.ImportStatus.Should().Be(BankImportStatus.Imported);
    }

    [Fact]
    public async Task RepayAsync_TheRemainder_ClosesTheDebt()
    {
        // Arrange
        var debt = Debt(DebtDirection.Lent, 300m);
        debt.RepaidAmount = 100m;
        var notification = Notification(BankTransactionDirection.Incoming, 200m);

        // Act
        var result = await _sut.RepayAsync(notification, _capital, debt, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        debt.RepaidAmount.Should().Be(300m);
        debt.IsPaid.Should().BeTrue();
    }

    [Fact]
    public async Task RepayAsync_MoreThanWhatIsLeft_FailsAndChangesNothing()
    {
        // Arrange
        var debt = Debt(DebtDirection.Lent, 300m);
        debt.RepaidAmount = 100m;
        var notification = Notification(BankTransactionDirection.Incoming, 250m);

        // Act
        var result = await _sut.RepayAsync(notification, _capital, debt, CancellationToken.None);

        // Assert
        result.Errors.Should().ContainSingle(e => e.Code == DomainErrors.Debt.RepaymentExceedsRemaining.Code);
        debt.RepaidAmount.Should().Be(100m);
        debt.IsPaid.Should().BeFalse();
        _capital.Balance.Should().Be(5000m);
        notification.ImportStatus.Should().Be(BankImportStatus.Pending);
    }

    [Fact]
    public async Task RepayAsync_OutgoingPaymentRepaysABorrowedDebt()
    {
        // Arrange
        var debt = Debt(DebtDirection.Borrowed, 300m);
        var notification = Notification(BankTransactionDirection.Outgoing, 300m);

        // Act
        var result = await _sut.RepayAsync(notification, _capital, debt, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        debt.IsPaid.Should().BeTrue();
        _capital.Balance.Should().Be(4700m);
    }

    [Fact]
    public async Task RepayAsync_WrongDirectionOrAlreadyPaid_Fails()
    {
        // Arrange
        var borrowed = Debt(DebtDirection.Borrowed, 300m);
        var paid = Debt(DebtDirection.Lent, 300m);
        paid.IsPaid = true;
        var incoming = Notification(BankTransactionDirection.Incoming, 100m);

        // Act
        var wrongDirection = await _sut.RepayAsync(incoming, _capital, borrowed, CancellationToken.None);
        var alreadyPaid = await _sut.RepayAsync(incoming, _capital, paid, CancellationToken.None);

        // Assert
        wrongDirection.Errors.Should().ContainSingle(e => e.Code == DomainErrors.Debt.NotRepayable.Code);
        alreadyPaid.Errors.Should().ContainSingle(e => e.Code == DomainErrors.Debt.NotRepayable.Code);
        _capital.Balance.Should().Be(5000m);
    }

    [Fact]
    public async Task RepayAsync_OtherCurrency_Fails()
    {
        // Arrange
        var debt = Debt(DebtDirection.Lent, 300m);
        var notification = Notification(BankTransactionDirection.Incoming, 100m);
        notification.Currency = "USD";

        // Act
        var result = await _sut.RepayAsync(notification, _capital, debt, CancellationToken.None);

        // Assert
        result.Errors.Should().ContainSingle(e => e.Code == DomainErrors.Bank.CurrencyMismatch.Code);
        debt.RepaidAmount.Should().Be(0m);
    }

    [Fact]
    public async Task RepayAsync_AlreadyImportedRow_ReplacesTheIncomeAndKeepsTheBalance()
    {
        // Arrange
        var debt = Debt(DebtDirection.Lent, 100m);
        var notification = Notification(BankTransactionDirection.Incoming, 100m);
        notification.ImportStatus = BankImportStatus.Imported;
        var income = new Income(9) { Amount = 100m, PaymentDate = DateTimeOffset.UtcNow, CapitalId = 1, CategoryId = 2, BankExternalId = "tx-1", CreatedBy = "owner" };
        _incomes.GetAllAsync(Arg.Any<ISpecification<Income>>(), Arg.Any<CancellationToken>()).Returns(new List<Income> { income });

        // Act
        var result = await _sut.RepayAsync(notification, _capital, debt, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _incomes.Received(1).Delete(income);
        _capital.Balance.Should().Be(5000m);
        debt.IsPaid.Should().BeTrue();
    }

    private static Debt Debt(
        DebtDirection direction,
        decimal amount)
        => new(7)
        {
            Item = "Darynka",
            Amount = amount,
            Currency = CurrencyType.UAH,
            Source = "Me",
            Recipient = "Darynka",
            BorrowedAt = DateTimeOffset.UtcNow.AddDays(-5),
            Direction = direction
        };

    private static BankNotification Notification(
        BankTransactionDirection direction,
        decimal amount)
        => new()
        {
            ExternalId = "tx-1",
            Kind = BankNotificationKind.Transaction,
            Direction = direction,
            Type = BankTransactionType.Transfer,
            Amount = amount,
            Currency = "UAH",
            OccurredAt = DateTimeOffset.UtcNow.AddHours(-1),
            ImportStatus = BankImportStatus.Pending,
            CreatedBy = "owner"
        };
}
