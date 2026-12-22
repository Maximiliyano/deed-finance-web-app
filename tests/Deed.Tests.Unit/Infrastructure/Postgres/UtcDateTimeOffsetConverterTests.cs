using Deed.Infrastructure.Persistence.Postgres;
using FluentAssertions;

namespace Deed.Tests.Unit.Infrastructure.Postgres;

public sealed class UtcDateTimeOffsetConverterTests
{
    [Fact]
    public void ConvertToProvider_NormalizesOffsetToUtcAndKeepsTheInstant()
    {
        // Arrange
        var converter = new UtcDateTimeOffsetConverter();
        var kyiv = new DateTimeOffset(2026, 7, 1, 12, 30, 0, TimeSpan.FromHours(3));

        // Act
        var result = (DateTimeOffset)converter.ConvertToProvider(kyiv)!;

        // Assert
        result.Offset.Should().Be(TimeSpan.Zero);
        result.Should().Be(kyiv);
        result.UtcDateTime.Should().Be(new DateTime(2026, 7, 1, 9, 30, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void ConvertFromProvider_ReturnsUtcValue()
    {
        // Arrange
        var converter = new UtcDateTimeOffsetConverter();
        var stored = new DateTimeOffset(2026, 7, 1, 9, 30, 0, TimeSpan.Zero);

        // Act
        var result = (DateTimeOffset)converter.ConvertFromProvider(stored)!;

        // Assert
        result.Offset.Should().Be(TimeSpan.Zero);
        result.Should().Be(stored);
    }
}
