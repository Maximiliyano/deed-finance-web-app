using Deed.Application.BankNotifications.Import;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using FluentAssertions;

namespace Deed.Tests.Unit.BankNotifications;

public sealed class OwnTransferRuleTests
{
    private static readonly DateTimeOffset At = new(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(10);

    [Fact]
    public void IsMatch_OppositeSameCurrencySameAmountWithinWindow_ReturnsTrue()
    {
        // Arrange
        var outgoing = Notification(BankTransactionDirection.Outgoing, 100m, "UAH", At);
        var incoming = Notification(BankTransactionDirection.Incoming, 100m, "UAH", At.AddMinutes(3));

        // Act
        var match = OwnTransferRule.IsMatch(outgoing, incoming, Window);

        // Assert
        match.Should().BeTrue();
    }

    [Fact]
    public void IsMatch_SameDirection_ReturnsFalse()
    {
        // Arrange
        var first = Notification(BankTransactionDirection.Incoming, 100m, "UAH", At);
        var second = Notification(BankTransactionDirection.Incoming, 100m, "UAH", At);

        // Act
        var match = OwnTransferRule.IsMatch(first, second, Window);

        // Assert
        match.Should().BeFalse();
    }

    [Fact]
    public void IsMatch_OutsideWindow_ReturnsFalse()
    {
        // Arrange
        var outgoing = Notification(BankTransactionDirection.Outgoing, 100m, "UAH", At);
        var incoming = Notification(BankTransactionDirection.Incoming, 100m, "UAH", At.AddMinutes(11));

        // Act
        var match = OwnTransferRule.IsMatch(outgoing, incoming, Window);

        // Assert
        match.Should().BeFalse();
    }

    [Fact]
    public void IsMatch_SameCurrencyDifferentAmount_ReturnsFalse()
    {
        // Arrange
        var outgoing = Notification(BankTransactionDirection.Outgoing, 100m, "UAH", At);
        var incoming = Notification(BankTransactionDirection.Incoming, 99m, "UAH", At);

        // Act
        var match = OwnTransferRule.IsMatch(outgoing, incoming, Window);

        // Assert
        match.Should().BeFalse();
    }

    [Fact]
    public void IsMatch_DifferentCurrenciesBothTransfers_ReturnsTrue()
    {
        // Arrange
        var outgoing = Notification(BankTransactionDirection.Outgoing, 100m, "USD", At, BankTransactionType.Transfer);
        var incoming = Notification(BankTransactionDirection.Incoming, 4100m, "UAH", At.AddMinutes(1), BankTransactionType.Transfer);

        // Act
        var match = OwnTransferRule.IsMatch(outgoing, incoming, Window);

        // Assert
        match.Should().BeTrue();
    }

    [Fact]
    public void IsMatch_DifferentCurrenciesWithoutTransferType_ReturnsFalse()
    {
        // Arrange
        var outgoing = Notification(BankTransactionDirection.Outgoing, 100m, "USD", At, BankTransactionType.Payment);
        var incoming = Notification(BankTransactionDirection.Incoming, 4100m, "UAH", At, BankTransactionType.Transfer);

        // Act
        var match = OwnTransferRule.IsMatch(outgoing, incoming, Window);

        // Assert
        match.Should().BeFalse();
    }

    [Theory]
    [InlineData(BankTransactionType.Exchange)]
    [InlineData(BankTransactionType.Withdrawal)]
    public void IsMatch_ExchangeOrWithdrawal_ReturnsFalse(BankTransactionType type)
    {
        // Arrange
        var outgoing = Notification(BankTransactionDirection.Outgoing, 100m, "UAH", At, type);
        var incoming = Notification(BankTransactionDirection.Incoming, 100m, "UAH", At);

        // Act
        var match = OwnTransferRule.IsMatch(outgoing, incoming, Window);

        // Assert
        match.Should().BeFalse();
    }

    [Fact]
    public void IsMatch_CounterpartAlreadyImported_ReturnsFalse()
    {
        // Arrange
        var outgoing = Notification(BankTransactionDirection.Outgoing, 100m, "UAH", At);
        var incoming = Notification(BankTransactionDirection.Incoming, 100m, "UAH", At);
        incoming.ImportStatus = BankImportStatus.Imported;

        // Act
        var match = OwnTransferRule.IsMatch(outgoing, incoming, Window);

        // Assert
        match.Should().BeFalse();
    }

    private static BankNotification Notification(
        BankTransactionDirection direction,
        decimal amount,
        string currency,
        DateTimeOffset occurredAt,
        BankTransactionType type = BankTransactionType.Payment)
        => new()
        {
            Kind = BankNotificationKind.Transaction,
            Direction = direction,
            Amount = amount,
            Currency = currency,
            Type = type,
            ExternalId = Guid.NewGuid().ToString("N"),
            OccurredAt = occurredAt,
            ImportStatus = BankImportStatus.Pending,
            CreatedBy = "owner"
        };
}
