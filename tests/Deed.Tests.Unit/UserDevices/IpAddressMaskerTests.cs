using Deed.Application.UserDevices;
using FluentAssertions;

namespace Deed.Tests.Unit.UserDevices;

public sealed class IpAddressMaskerTests
{
    [Theory]
    [InlineData("203.0.113.57", "203.0.113.x")]
    [InlineData(" 203.0.113.57 ", "203.0.113.x")]
    [InlineData("203.0.113.57, 10.0.0.1", "203.0.113.x")]
    [InlineData("::ffff:203.0.113.57", "203.0.113.x")]
    [InlineData("2001:db8:85a3:8d3:1319:8a2e:370:7348", "2001:db8:85a3::")]
    [InlineData("2001:db8:85a3::1", "2001:db8:85a3::")]
    public void Mask_ValidAddress_HidesTheHostPart(
        string value,
        string expected)
    {
        // Arrange

        // Act
        var masked = IpAddressMasker.Mask(value);

        // Assert
        masked.Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("unknown")]
    [InlineData("not an address")]
    public void Mask_MissingOrInvalidAddress_ReturnsNull(string? value)
    {
        // Arrange

        // Act
        var masked = IpAddressMasker.Mask(value);

        // Assert
        masked.Should().BeNull();
    }
}
