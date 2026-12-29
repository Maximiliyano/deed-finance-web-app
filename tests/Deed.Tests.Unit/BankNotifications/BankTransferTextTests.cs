using Deed.Application.BankNotifications.Import;
using Deed.Domain.Entities;
using FluentAssertions;

namespace Deed.Tests.Unit.BankNotifications;

public sealed class BankTransferTextTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("На свою картку")]
    [InlineData("Переказ")]
    [InlineData("Зняття з картки")]
    [InlineData("Переказ на карту 5375")]
    [InlineData("Transfer to own card")]
    public void IsAnonymous_OnlyTransferWording_IsTrue(string? counterparty)
    {
        // Arrange
        var notification = Notification(counterparty);

        // Act
        var result = BankTransferText.IsAnonymous(notification);

        // Assert
        result.Should().BeTrue();
    }

    [Theory]
    [InlineData("Іван Петренко")]
    [InlineData("Даринка-Зеновія")]
    [InlineData("Переказ Іван П.")]
    [InlineData("SILPO")]
    public void IsAnonymous_ContainsAName_IsFalse(string counterparty)
    {
        // Arrange
        var notification = Notification(counterparty);

        // Act
        var result = BankTransferText.IsAnonymous(notification);

        // Assert
        result.Should().BeFalse();
    }

    private static BankNotification Notification(string? counterparty)
        => new() { ExternalId = "x", Counterparty = counterparty };
}
