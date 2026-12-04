using Deed.Application.Statements;
using FluentAssertions;

namespace Deed.Tests.Unit.Statements;

public sealed class StatementValuesTests
{
    [Theory]
    [InlineData("-150.00", -150.00)]
    [InlineData("+30 000.00", 30000.00)]
    [InlineData("1 234,56", 1234.56)]
    [InlineData("1,234.56", 1234.56)]
    [InlineData("1.234,56", 1234.56)]
    [InlineData("-150,00 UAH", -150.00)]
    [InlineData("150.00 ₴", 150.00)]
    [InlineData("− 25,50", -25.50)]
    [InlineData("(40.00)", -40.00)]
    [InlineData("0,50", 0.50)]
    [InlineData("-1234.5", -1234.5)]
    public void TryParseAmount_ReadableAmounts_AreParsedWithTheirSign(
        string text,
        double expected)
    {
        // Act
        var parsed = StatementValues.TryParseAmount(text, out var value);

        // Assert
        parsed.Should().BeTrue();
        value.Should().Be((decimal)expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("--5")]
    [InlineData("5-5")]
    [InlineData("-")]
    public void TryParseAmount_NotAnAmount_IsRejected(string text)
    {
        // Act
        var parsed = StatementValues.TryParseAmount(text, out _);

        // Assert
        parsed.Should().BeFalse();
    }

    [Theory]
    [InlineData("26.11.2026", 2026, 11, 26, 12, 0)]
    [InlineData("26.11.26", 2026, 11, 26, 12, 0)]
    [InlineData("2026-11-26", 2026, 11, 26, 12, 0)]
    [InlineData("26/11/2026 14:05", 2026, 11, 26, 14, 5)]
    [InlineData("2026-11-26 09:30:15", 2026, 11, 26, 9, 30)]
    [InlineData("46352.6041666667", 2026, 11, 26, 14, 30)]
    public void TryParseDate_KnownFormatsAndExcelSerials_AreParsed(
        string text,
        int year,
        int month,
        int day,
        int hour,
        int minute)
    {
        // Act
        var parsed = StatementValues.TryParseDate(text, out var value);

        // Assert
        parsed.Should().BeTrue();
        value.Should().Be(new DateTimeOffset(year, month, day, hour, minute, value.Second, TimeSpan.Zero));
    }

    [Theory]
    [InlineData("31.02.2026")]
    [InlineData("26.13.2026")]
    [InlineData("hello")]
    [InlineData("26.11.2026 25:00")]
    [InlineData("12.5")]
    public void TryParseDate_ImpossibleDates_AreRejected(string text)
    {
        // Act
        var parsed = StatementValues.TryParseDate(text, out _);

        // Assert
        parsed.Should().BeFalse();
    }

    [Theory]
    [InlineData("UAH", "UAH")]
    [InlineData("uah", "UAH")]
    [InlineData("грн", "UAH")]
    [InlineData("₴", "UAH")]
    [InlineData("$", "USD")]
    [InlineData("EUR", "EUR")]
    [InlineData("  ", null)]
    [InlineData(null, null)]
    public void NormalizeCurrency_ReturnsTheIsoCode(
        string? text,
        string? expected)
    {
        // Act
        var currency = StatementValues.NormalizeCurrency(text);

        // Assert
        currency.Should().Be(expected);
    }
}
