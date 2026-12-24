using Deed.Application.BankContacts;
using Deed.Domain.Entities;
using FluentAssertions;

namespace Deed.Tests.Unit.BankContacts;

public sealed class BankOwnAccountMatcherTests
{
    private static readonly BankConnection Mono = new(1) { EncryptedToken = "e", AccountIban = "UA213223130000026007233566001", Label = "Mono *1234" };

    [Fact]
    public void Build_TakesTheIbanAndTheCardTailFromTheLabel()
    {
        // Arrange
        // Act
        var own = BankOwnIdentifiersBuilder.Build([Mono]);

        // Assert
        own.Ibans.Should().ContainSingle().Which.Should().Be("UA213223130000026007233566001");
        own.CardTails.Should().ContainSingle().Which.Should().Be("1234");
    }

    [Theory]
    [InlineData("Переказ на картку *1234", null)]
    [InlineData("Переказ", "UA213223130000026007233566001")]
    [InlineData("На картку 1234", null)]
    public void MentionsOwnAccount_OwnCardOrIban_IsTrue(
        string purpose,
        string? counterpartyAccount)
    {
        // Arrange
        var own = BankOwnIdentifiersBuilder.Build([Mono]);
        var notification = new BankNotification { ExternalId = "x", Purpose = purpose, CounterpartyAccount = counterpartyAccount };

        // Act
        var result = BankCounterpartyMatcher.MentionsOwnAccount(notification, own);

        // Assert
        result.Should().BeTrue();
    }

    [Theory]
    [InlineData("Переказ на картку *9999", null)]
    [InlineData("Оплата 1234 UAH", null)]
    [InlineData("Переказ", "UA000000000000000000000000000")]
    public void MentionsOwnAccount_OtherCardOrIban_IsFalse(
        string purpose,
        string? counterpartyAccount)
    {
        // Arrange
        var own = BankOwnIdentifiersBuilder.Build([Mono]);
        var notification = new BankNotification { ExternalId = "x", Purpose = purpose, CounterpartyAccount = counterpartyAccount };

        // Act
        var result = BankCounterpartyMatcher.MentionsOwnAccount(notification, own);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public void MentionsOwnAccount_NoOwnIdentifiers_IsFalse()
    {
        // Arrange
        var notification = new BankNotification { ExternalId = "x", Purpose = "Переказ на картку *1234" };

        // Act
        var result = BankCounterpartyMatcher.MentionsOwnAccount(notification, BankOwnIdentifiers.Empty);

        // Assert
        result.Should().BeFalse();
    }
}
