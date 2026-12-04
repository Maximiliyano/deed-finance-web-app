using Deed.Application.TransferRequests;
using FluentAssertions;

namespace Deed.Tests.Unit.TransferRequests;

public sealed class EmailMaskerTests
{
    [Theory]
    [InlineData("alice@example.com", "al***@example.com")]
    [InlineData("  Bob.Smith@Mail.org ", "Bo***@Mail.org")]
    [InlineData("a@example.com", "a***@example.com")]
    [InlineData("ab@example.com", "a***@example.com")]
    [InlineData("noatsign", "no***")]
    [InlineData("x", "x")]
    public void Mask_HidesTheRestOfTheLocalPart(
        string email,
        string expected)
    {
        // Arrange

        // Act
        var masked = EmailMasker.Mask(email);

        // Assert
        masked.Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Mask_EmptyValue_ReturnsNull(string? email)
    {
        // Arrange

        // Act
        var masked = EmailMasker.Mask(email);

        // Assert
        masked.Should().BeNull();
    }
}
