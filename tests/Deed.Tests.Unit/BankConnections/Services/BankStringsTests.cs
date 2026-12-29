using Deed.Application.BankConnections.Service;
using FluentAssertions;

namespace Deed.Tests.Unit.BankConnections.Services;

public sealed class BankStringsTests
{
    [Fact]
    public void Truncate_Null_ReturnsNull()
    {
        // Arrange

        // Act
        var result = BankStrings.Truncate(null, 10);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void Truncate_ShortValue_ReturnsItUnchanged()
    {
        // Arrange

        // Act
        var result = BankStrings.Truncate("Silpo", 10);

        // Assert
        result.Should().Be("Silpo");
    }

    [Fact]
    public void Truncate_LongValue_CutsToTheMaximum()
    {
        // Arrange

        // Act
        var result = BankStrings.Truncate("abcdefghij", 4);

        // Assert
        result.Should().Be("abcd");
    }

    [Fact]
    public void Truncate_NulCharacter_RemovesItBecausePostgresRejectsIt()
    {
        // Arrange

        // Act
        var result = BankStrings.Truncate("Sil\0po", 10);

        // Assert
        result.Should().Be("Silpo");
    }

    [Fact]
    public void Truncate_CutInsideSurrogatePair_DropsTheHalfCharacter()
    {
        // Arrange
        const string value = "ab\U0001F600cd";

        // Act
        var result = BankStrings.Truncate(value, 3);

        // Assert
        result.Should().Be("ab");
    }
}
