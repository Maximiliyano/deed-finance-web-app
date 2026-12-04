using Deed.Application.BankContacts;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using FluentAssertions;

namespace Deed.Tests.Unit.BankContacts;

public sealed class BankCounterpartyMatcherTests
{
    [Theory]
    [InlineData("Перекладено з картки 5375 41** **** 1234", null)]
    [InlineData("Переказ на картку *1234", null)]
    [InlineData("Від: 5375414112341234", null)]
    [InlineData("Іван", "Переказ з карти 5375 **** **** 1234")]
    public void Match_CardTail_FindsTheContact(
        string counterparty,
        string? purpose)
    {
        // Arrange
        var contacts = new List<BankContact> { Contact(1, "Ivan Petrenko", Id(BankContactIdentifierType.Card, "1234")) };

        // Act
        var match = BankCounterpartyMatcher.Match(Notification(counterparty, purpose), contacts);

        // Assert
        match.Should().NotBeNull();
        match!.Contact.Id.Should().Be(1);
        match.ByIdentifier.Should().BeTrue();
    }

    [Theory]
    [InlineData("+380 67 123 45 67")]
    [InlineData("0671234567")]
    [InlineData("Переказ на 380671234567")]
    public void Match_PhoneInAnyFormat_FindsTheContact(string text)
    {
        // Arrange
        var contacts = new List<BankContact> { Contact(1, "Ivan Petrenko", Id(BankContactIdentifierType.Phone, "671234567")) };

        // Act
        var match = BankCounterpartyMatcher.Match(Notification(text, null), contacts);

        // Assert
        match.Should().NotBeNull();
        match!.ByIdentifier.Should().BeTrue();
    }

    [Fact]
    public void Match_IbanTail_FindsTheContact()
    {
        // Arrange
        var contacts = new List<BankContact> { Contact(1, "Shop", Id(BankContactIdentifierType.Iban, "UA213223130000026007233566001")) };

        // Act
        var match = BankCounterpartyMatcher.Match(Notification("Rahunok UA21 3223 1300 0002 6007 2335 66001", null), contacts);

        // Assert
        match.Should().NotBeNull();
    }

    [Fact]
    public void Match_SameCardOnTwoContacts_ReturnsNull()
    {
        // Arrange
        var contacts = new List<BankContact>
        {
            Contact(1, "Ivan Petrenko", Id(BankContactIdentifierType.Card, "1234")),
            Contact(2, "Olena Petrenko", Id(BankContactIdentifierType.Card, "1234"))
        };

        // Act
        var match = BankCounterpartyMatcher.Match(Notification("Картка *1234", null), contacts);

        // Assert
        match.Should().BeNull();
    }

    [Fact]
    public void Match_OtherCardTail_ReturnsNull()
    {
        // Arrange
        var contacts = new List<BankContact> { Contact(1, "Ivan Petrenko", Id(BankContactIdentifierType.Card, "1234")) };

        // Act
        var match = BankCounterpartyMatcher.Match(Notification("Картка *9999", null), contacts);

        // Assert
        match.Should().BeNull();
    }

    [Fact]
    public void Match_FullNameInText_MatchesByNameOnly()
    {
        // Arrange
        var contacts = new List<BankContact> { Contact(1, "Ivan Petrenko", Id(BankContactIdentifierType.Card, "1234")) };

        // Act
        var match = BankCounterpartyMatcher.Match(Notification("PETRENKO IVAN", null), contacts);

        // Assert
        match.Should().NotBeNull();
        match!.ByIdentifier.Should().BeFalse();
    }

    [Theory]
    [InlineData("Ivan")]
    [InlineData("Ivanovich Petrenko")]
    [InlineData("Ivanna Petrenkova")]
    public void Match_OnlyPartOfTheName_ReturnsNull(string counterparty)
    {
        // Arrange
        var contacts = new List<BankContact> { Contact(1, "Ivan Petrenko", Id(BankContactIdentifierType.Card, "1234")) };

        // Act
        var match = BankCounterpartyMatcher.Match(Notification(counterparty, null), contacts);

        // Assert
        match.Should().BeNull();
    }

    [Fact]
    public void Match_SingleWordNameContact_NeverMatchesByName()
    {
        // Arrange
        var contacts = new List<BankContact> { Contact(1, "Ivan", Id(BankContactIdentifierType.Card, "1234")) };

        // Act
        var match = BankCounterpartyMatcher.Match(Notification("Ivan", null), contacts);

        // Assert
        match.Should().BeNull();
    }

    [Fact]
    public void Match_OwnContactIsNeverMatchedByName()
    {
        // Arrange
        var own = Contact(1, "Ivan Petrenko", Id(BankContactIdentifierType.Card, "1234"));
        own.IsOwn = true;

        // Act
        var match = BankCounterpartyMatcher.Match(Notification("Ivan Petrenko", null), [own]);

        // Assert
        match.Should().BeNull();
    }

    [Fact]
    public void Match_IdentifierWinsOverAnotherContactsName()
    {
        // Arrange
        var contacts = new List<BankContact>
        {
            Contact(1, "Ivan Petrenko", Id(BankContactIdentifierType.Card, "1234")),
            Contact(2, "Olena Koval", Id(BankContactIdentifierType.Card, "9999"))
        };

        // Act
        var match = BankCounterpartyMatcher.Match(Notification("Olena Koval *1234", null), contacts);

        // Assert
        match!.Contact.Id.Should().Be(1);
    }

    [Fact]
    public void Match_NoContacts_ReturnsNull()
    {
        // Arrange / Act
        var match = BankCounterpartyMatcher.Match(Notification("Ivan Petrenko", null), []);

        // Assert
        match.Should().BeNull();
    }

    private static BankContactIdentifier Id(
        BankContactIdentifierType type,
        string value)
        => new() { Type = type, Value = value };

    private static BankContact Contact(
        int id,
        string name,
        params BankContactIdentifier[] identifiers)
        => new(id) { Name = name, Identifiers = [.. identifiers] };

    private static BankNotification Notification(
        string? counterparty,
        string? purpose)
        => new()
        {
            ExternalId = "tx-1",
            Counterparty = counterparty,
            Purpose = purpose,
            Kind = BankNotificationKind.Transaction,
            Direction = BankTransactionDirection.Incoming,
            Amount = 100m,
            Currency = "UAH"
        };
}
