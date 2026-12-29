using Deed.Application.BankNotifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using FluentAssertions;

namespace Deed.Tests.Unit.BankNotifications;

public sealed class BankTextTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Clip_WithoutText_ReturnsNull(string? text)
    {
        // Act
        var clipped = BankText.Clip(text, 10);

        // Assert
        clipped.Should().BeNull();
    }

    [Fact]
    public void Clip_TrimsAndCutsToTheLimit()
    {
        // Act
        var clipped = BankText.Clip("  abcdefghij  ", 4);

        // Assert
        clipped.Should().Be("abcd");
    }

    [Fact]
    public void Clip_NeverCutsASurrogatePairInHalf()
    {
        // Act
        var clipped = BankText.Clip("ab😀cd", 3);

        // Assert
        clipped.Should().Be("ab");
    }

    [Theory]
    [InlineData(BankTransactionDirection.Outgoing, CategoryType.Expenses)]
    [InlineData(BankTransactionDirection.Incoming, CategoryType.Incomes)]
    public void ToCategoryType_MapsTheDirection(
        BankTransactionDirection direction,
        CategoryType expected)
    {
        // Act
        var type = direction.ToCategoryType();

        // Assert
        type.Should().Be(expected);
    }

    [Fact]
    public void CapitalConflict_ReportsACurrencyMismatchBeforeSavingsOnly()
    {
        // Arrange
        var capital = new Capital(1) { Name = "Savings", Balance = 0m, Currency = CurrencyType.USD, OnlyForSavings = true };
        var notification = new BankNotification { ExternalId = "tx", Direction = BankTransactionDirection.Outgoing, Currency = "UAH" };

        // Act
        var conflict = notification.CapitalConflict(capital);

        // Assert
        conflict.Should().Be(DomainErrors.Bank.CurrencyMismatch);
    }

    [Fact]
    public void CapitalConflict_OutgoingFromASavingsCapital_IsRejected()
    {
        // Arrange
        var capital = new Capital(1) { Name = "Savings", Balance = 0m, Currency = CurrencyType.UAH, OnlyForSavings = true };
        var outgoing = new BankNotification { ExternalId = "tx", Direction = BankTransactionDirection.Outgoing, Currency = "UAH" };
        var incoming = new BankNotification { ExternalId = "tx", Direction = BankTransactionDirection.Incoming, Currency = "UAH" };

        // Act
        var outgoingConflict = outgoing.CapitalConflict(capital);
        var incomingConflict = incoming.CapitalConflict(capital);

        // Assert
        outgoingConflict.Should().Be(DomainErrors.Capital.ForSavingsOnly);
        incomingConflict.Should().BeNull();
    }

    [Fact]
    public void ApplyTo_AddsIncomingAndSubtractsOutgoing()
    {
        // Arrange
        var capital = new Capital(1) { Name = "Main", Balance = 100m, Currency = CurrencyType.UAH };

        // Act
        new BankNotification { ExternalId = "tx", Direction = BankTransactionDirection.Incoming, Amount = 30m }.ApplyTo(capital);
        new BankNotification { ExternalId = "tx", Direction = BankTransactionDirection.Outgoing, Amount = 10m }.ApplyTo(capital);

        // Assert
        capital.Balance.Should().Be(120m);
    }

    [Fact]
    public void MarkImported_SetsTheStatusAndClearsTheHold()
    {
        // Arrange
        var notification = new BankNotification { ExternalId = "tx", ImportStatus = BankImportStatus.Pending, HeldUntil = DateTimeOffset.UtcNow.AddHours(1) };

        // Act
        notification.MarkImported();

        // Assert
        notification.ImportStatus.Should().Be(BankImportStatus.Imported);
        notification.HeldUntil.Should().BeNull();
    }
}
