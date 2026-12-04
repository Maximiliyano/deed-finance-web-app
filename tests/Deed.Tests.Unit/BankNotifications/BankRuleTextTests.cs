using Deed.Application.BankRules;
using Deed.Domain.Entities;
using FluentAssertions;

namespace Deed.Tests.Unit.BankNotifications;

public sealed class BankRuleTextTests
{
    [Theory]
    [InlineData("silpo", true)]
    [InlineData("SILPO", true)]
    [InlineData("market 12", true)]
    [InlineData("Kyiv", true)]
    [InlineData("si", false)]
    [InlineData("123", false)]
    [InlineData("atb", false)]
    [InlineData("", false)]
    public void IsUsableText_NeedsThreeCharactersALetterAndAPlaceInTheTransaction(
        string text,
        bool expected)
    {
        // Arrange
        var notification = new BankNotification
        {
            ExternalId = "tx-1",
            Counterparty = "Silpo market 12",
            Purpose = "Payment in Kyiv 123"
        };

        // Act
        var usable = BankRuleManager.IsUsableText(notification, text);

        // Assert
        usable.Should().Be(expected);
    }

    [Fact]
    public void IsUsableText_TextFoundOnlyInThePurpose_IsAccepted()
    {
        // Arrange
        var notification = new BankNotification { ExternalId = "tx-1", Counterparty = "Card payment", Purpose = "Monthly rent" };

        // Act
        var usable = BankRuleManager.IsUsableText(notification, "rent");

        // Assert
        usable.Should().BeTrue();
    }
}
