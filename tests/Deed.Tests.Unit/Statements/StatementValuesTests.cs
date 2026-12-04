using Deed.Application.Statements;
using FluentAssertions;

namespace Deed.Tests.Unit.Statements;

public sealed class StatementValuesTests
{
    [Theory]
    [InlineData("-150.00", -150.00, null)]
    [InlineData("+30 000.00", 30000.00, null)]
    [InlineData("1 234,56", 1234.56, null)]
    [InlineData("1,234.56", 1234.56, null)]
    [InlineData("1.234,56", 1234.56, null)]
    [InlineData("-150,00 UAH", -150.00, "UAH")]
    [InlineData("150.00 ₴", 150.00, "UAH")]
    [InlineData("− 25,50 $", -25.50, "USD")]
    [InlineData("(40.00)", -40.00, null)]
    [InlineData("0,50", 0.50, null)]
    [InlineData("12 EUR", 12, "EUR")]
    public void TryParseAmount_ReadableAmounts_AreParsedWithSignAndCurrency(string text, double expected, string? currency)
    {
        // Act
        var parsed = StatementValues.TryParseAmount(text, out var value, out var found);

        // Assert
        parsed.Should().BeTrue();
        value.Should().Be((decimal)expected);
        found.Should().Be(currency);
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
        var parsed = StatementValues.TryParseAmount(text, out _, out _);

        // Assert
        parsed.Should().BeFalse();
    }

    [Theory]
    [InlineData("26.11.2026", 2026, 11, 26, 12, 0)]
    [InlineData("26.11.26", 2026, 11, 26, 12, 0)]
    [InlineData("2026-11-26", 2026, 11, 26, 12, 0)]
    [InlineData("26/11/2026 14:05", 2026, 11, 26, 14, 5)]
    [InlineData("1.2.2026 09:30:15", 2026, 2, 1, 9, 30)]
    public void TryParseDate_KnownFormats_AreParsed(string text, int year, int month, int day, int hour, int minute)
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
    public void TryParseDate_ImpossibleDates_AreRejected(string text)
    {
        // Act
        var parsed = StatementValues.TryParseDate(text, out _);

        // Assert
        parsed.Should().BeFalse();
    }

    [Theory]
    [InlineData("26.11.2026", true, false)]
    [InlineData("2026-11-26", true, false)]
    [InlineData("14:05", false, true)]
    [InlineData("14:05:09", false, true)]
    [InlineData("Silpo", false, false)]
    [InlineData("26.11.2026,", false, false)]
    public void Tokens_AreClassifiedAsWholeWords(string text, bool isDate, bool isTime)
    {
        // Assert
        StatementValues.IsDateToken(text).Should().Be(isDate);
        StatementValues.IsTimeToken(text).Should().Be(isTime);
    }

    [Fact]
    public void FindIban_ReadsAUkrainianIbanFromText()
    {
        // Act
        var iban = StatementValues.FindIban("Account UA213223130000026007233566001 statement");

        // Assert
        iban.Should().Be("UA213223130000026007233566001");
    }

    [Fact]
    public void FindAmounts_ReturnsEveryTwoDecimalAmountInOrder()
    {
        // Act
        var amounts = StatementValues.FindAmounts("Closing balance 12 345,67 UAH (opening 1 000.00)");

        // Assert
        amounts.Should().Equal(12345.67m, 1000.00m);
    }
}
