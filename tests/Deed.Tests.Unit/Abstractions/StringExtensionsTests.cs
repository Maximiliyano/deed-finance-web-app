using Deed.Application.Abstractions;
using FluentAssertions;

namespace Deed.Tests.Unit.Abstractions;

public sealed class StringExtensionsTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void TrimOrNull_ForNullOrBlank_ReturnsNull(string? value)
    {
        // Act
        var result = value.TrimOrNull();

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void TrimOrNull_ForText_ReturnsTrimmedText()
    {
        // Act
        var result = "  note  ".TrimOrNull();

        // Assert
        result.Should().Be("note");
    }
}
