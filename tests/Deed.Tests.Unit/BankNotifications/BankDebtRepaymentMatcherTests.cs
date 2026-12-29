using Deed.Application.BankNotifications.Import;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using FluentAssertions;

namespace Deed.Tests.Unit.BankNotifications;

public sealed class BankDebtRepaymentMatcherTests
{
    private static readonly DateTimeOffset Borrowed = new(2026, 3, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Match_EveryConditionHolds_ReturnsTheDebt()
    {
        // Arrange
        var debt = Debt();

        // Act
        var result = BankDebtRepaymentMatcher.Match(Notification(), true, [debt], 1, 365);

        // Assert
        result.Debt.Should().BeSameAs(debt);
        result.Unclear.Should().BeFalse();
    }

    [Fact]
    public void Match_NoOpenDebtInTheOppositeDirection_IsNotApplicable()
    {
        // Arrange
        var sameDirection = Debt(DebtDirection.Borrowed);

        // Act
        var result = BankDebtRepaymentMatcher.Match(Notification(), true, [sameDirection], 1, 365);

        // Assert
        result.Should().BeSameAs(BankRepaymentResult.NotApplicable);
    }

    [Fact]
    public void Match_OutgoingPaymentClosesABorrowedDebt()
    {
        // Arrange
        var debt = Debt(DebtDirection.Borrowed);
        var notification = Notification(BankTransactionDirection.Outgoing);

        // Act
        var result = BankDebtRepaymentMatcher.Match(notification, true, [debt], 1, 365);

        // Assert
        result.Debt.Should().BeSameAs(debt);
    }

    [Fact]
    public void Match_NameOnlyMatch_NeedsYou()
    {
        // Arrange / Act
        var result = BankDebtRepaymentMatcher.Match(Notification(), false, [Debt()], 1, 365);

        // Assert
        result.Debt.Should().BeNull();
        result.Unclear.Should().BeTrue();
    }

    [Fact]
    public void Match_TwoOpenDebtsInTheDirection_NeedsYou()
    {
        // Arrange
        var debts = new List<Debt> { Debt(), Debt() };

        // Act
        var result = BankDebtRepaymentMatcher.Match(Notification(), true, debts, 1, 365);

        // Assert
        result.Debt.Should().BeNull();
        result.Unclear.Should().BeTrue();
    }

    [Fact]
    public void Match_DebtNotCreatedFromTheBank_StillMatchesThroughTheContact()
    {
        // Arrange
        var debt = Debt();
        debt.BankExternalId = null;

        // Act
        var result = BankDebtRepaymentMatcher.Match(Notification(), true, [debt], 1, 365);

        // Assert
        result.Debt.Should().BeSameAs(debt);
    }

    [Theory]
    [InlineData(400.01)]
    [InlineData(800)]
    public void Match_AmountAboveWhatIsLeft_NeedsYou(double amount)
    {
        // Arrange
        var notification = Notification();
        notification.Amount = (decimal)amount;

        // Act
        var result = BankDebtRepaymentMatcher.Match(notification, true, [Debt()], 1, 365);

        // Assert
        result.Debt.Should().BeNull();
        result.Unclear.Should().BeTrue();
    }

    [Theory]
    [InlineData(399.99)]
    [InlineData(200)]
    public void Match_PartialAmount_ReturnsTheDebt(double amount)
    {
        // Arrange
        var notification = Notification();
        notification.Amount = (decimal)amount;
        var debt = Debt();

        // Act
        var result = BankDebtRepaymentMatcher.Match(notification, true, [debt], 1, 365);

        // Assert
        result.Debt.Should().BeSameAs(debt);
    }

    [Fact]
    public void Match_AlreadyPartlyRepaid_ComparesWithWhatIsLeft()
    {
        // Arrange
        var debt = Debt();
        debt.RepaidAmount = 300m;
        var notification = Notification();
        notification.Amount = 150m;

        // Act
        var result = BankDebtRepaymentMatcher.Match(notification, true, [debt], 1, 365);

        // Assert
        result.Debt.Should().BeNull();
        result.Unclear.Should().BeTrue();
    }

    [Fact]
    public void Match_OtherCurrency_NeedsYou()
    {
        // Arrange
        var notification = Notification();
        notification.Currency = "USD";

        // Act
        var result = BankDebtRepaymentMatcher.Match(notification, true, [Debt()], 1, 365);

        // Assert
        result.Unclear.Should().BeTrue();
    }

    [Fact]
    public void Match_PaidBeforeTheDebtWasTaken_NeedsYou()
    {
        // Arrange
        var notification = Notification();
        notification.OccurredAt = Borrowed.AddMinutes(-1);

        // Act
        var result = BankDebtRepaymentMatcher.Match(notification, true, [Debt()], 1, 365);

        // Assert
        result.Unclear.Should().BeTrue();
    }

    [Fact]
    public void Match_PaidAfterTheMaximumAge_NeedsYou()
    {
        // Arrange
        var notification = Notification();
        notification.OccurredAt = Borrowed.AddDays(366);

        // Act
        var result = BankDebtRepaymentMatcher.Match(notification, true, [Debt()], 1, 365);

        // Assert
        result.Unclear.Should().BeTrue();
    }

    [Fact]
    public void Match_AnotherBankAccount_NeedsYou()
    {
        // Arrange / Act
        var result = BankDebtRepaymentMatcher.Match(Notification(), true, [Debt()], 2, 365);

        // Assert
        result.Unclear.Should().BeTrue();
    }

    [Theory]
    [InlineData("Подарунок на день народження")]
    [InlineData("gift for you")]
    [InlineData("З днем народження!")]
    public void Match_PurposeSaysItIsSomethingElse_NeedsYou(string purpose)
    {
        // Arrange
        var notification = Notification();
        notification.Purpose = purpose;

        // Act
        var result = BankDebtRepaymentMatcher.Match(notification, true, [Debt()], 1, 365);

        // Assert
        result.Debt.Should().BeNull();
        result.Unclear.Should().BeTrue();
    }

    [Fact]
    public void Match_NoDebts_IsNotApplicable()
    {
        // Arrange / Act
        var result = BankDebtRepaymentMatcher.Match(Notification(), true, [], 1, 365);

        // Assert
        result.Should().BeSameAs(BankRepaymentResult.NotApplicable);
    }

    private static Debt Debt(DebtDirection direction = DebtDirection.Lent)
        => new(1)
        {
            Item = "Ivan",
            Amount = 400m,
            Currency = CurrencyType.UAH,
            Source = "Me",
            Recipient = "Ivan",
            BorrowedAt = Borrowed,
            Direction = direction,
            CapitalId = 1,
            BankExternalId = "tx-0",
            ContactId = 5
        };

    private static BankNotification Notification(BankTransactionDirection direction = BankTransactionDirection.Incoming)
        => new()
        {
            ExternalId = "tx-1",
            Kind = BankNotificationKind.Transaction,
            Direction = direction,
            Amount = 400m,
            Currency = "UAH",
            Counterparty = "Ivan Petrenko",
            Purpose = "Повернення",
            OccurredAt = Borrowed.AddDays(10)
        };
}
