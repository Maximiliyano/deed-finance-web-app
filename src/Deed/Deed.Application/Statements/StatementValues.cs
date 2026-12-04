using System.Globalization;
using System.Text.RegularExpressions;

namespace Deed.Application.Statements;

internal static partial class StatementValues
{
    private const double MinSerialDate = 20000;
    private const double MaxSerialDate = 80000;

    internal static bool TryParseAmount(
        string text,
        out decimal value)
    {
        value = 0m;

        var cleaned = text
            .Replace('\u2212', '-')
            .Replace('\u2013', '-')
            .Replace('\u2014', '-');
        var negative = cleaned.Contains('(') && cleaned.Contains(')');

        cleaned = NotNumberChars().Replace(cleaned, string.Empty);

        if (cleaned.Length == 0 || cleaned.Count(c => c is '-' or '+') > 1 || cleaned.Length > 1 && cleaned[1..].IndexOfAny(['-', '+']) >= 0)
        {
            return false;
        }

        if (cleaned[0] == '-')
        {
            negative = true;
        }

        cleaned = cleaned.TrimStart('-', '+');

        if (cleaned.Length == 0 || !char.IsDigit(cleaned[0]))
        {
            return false;
        }

        if (!decimal.TryParse(NormalizeSeparators(cleaned), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number))
        {
            return false;
        }

        value = negative ? -number : number;

        return true;
    }

    internal static bool TryParseDate(
        string text,
        out DateTimeOffset value)
    {
        value = default;

        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var serial) && serial is > MinSerialDate and < MaxSerialDate)
        {
            value = new DateTimeOffset(DateTime.SpecifyKind(DateTime.FromOADate(serial), DateTimeKind.Utc));

            return true;
        }

        var match = DatePattern().Match(text);

        if (!match.Success)
        {
            return false;
        }

        int day;
        int month;
        int year;

        if (match.Groups["iy"].Success)
        {
            year = int.Parse(match.Groups["iy"].Value, CultureInfo.InvariantCulture);
            month = int.Parse(match.Groups["im"].Value, CultureInfo.InvariantCulture);
            day = int.Parse(match.Groups["id"].Value, CultureInfo.InvariantCulture);
        }
        else
        {
            day = int.Parse(match.Groups["d"].Value, CultureInfo.InvariantCulture);
            month = int.Parse(match.Groups["m"].Value, CultureInfo.InvariantCulture);
            year = int.Parse(match.Groups["y"].Value, CultureInfo.InvariantCulture);

            if (year < 100)
            {
                year += 2000;
            }
        }

        if (year is < 2000 or > 2100 || month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(year, month))
        {
            return false;
        }

        var hour = 12;
        var minute = 0;
        var second = 0;
        var time = TimePattern().Match(text);

        if (time.Success)
        {
            hour = int.Parse(time.Groups["h"].Value, CultureInfo.InvariantCulture);
            minute = int.Parse(time.Groups["mi"].Value, CultureInfo.InvariantCulture);
            second = time.Groups["s"].Success ? int.Parse(time.Groups["s"].Value, CultureInfo.InvariantCulture) : 0;

            if (hour > 23 || minute > 59 || second > 59)
            {
                return false;
            }
        }

        value = new DateTimeOffset(year, month, day, hour, minute, second, TimeSpan.Zero);

        return true;
    }

    internal static string? NormalizeCurrency(string? text)
    {
        var trimmed = text?.Trim();

        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        var code = CurrencyCodePattern().Match(trimmed);

        if (code.Success)
        {
            return code.Value.ToUpperInvariant();
        }

        if (trimmed.Contains('₴', StringComparison.Ordinal) || trimmed.Contains("грн", StringComparison.OrdinalIgnoreCase))
        {
            return "UAH";
        }

        if (trimmed.Contains('$', StringComparison.Ordinal))
        {
            return "USD";
        }

        if (trimmed.Contains('€', StringComparison.Ordinal))
        {
            return "EUR";
        }

        if (trimmed.Contains("zł", StringComparison.OrdinalIgnoreCase))
        {
            return "PLN";
        }

        return trimmed.Contains("kč", StringComparison.OrdinalIgnoreCase) ? "CZK" : trimmed.ToUpperInvariant();
    }

    private static string NormalizeSeparators(string number)
    {
        var lastDot = number.LastIndexOf('.');
        var lastComma = number.LastIndexOf(',');

        if (lastDot >= 0 && lastComma >= 0)
        {
            var decimalIndex = Math.Max(lastDot, lastComma);
            var integer = number[..decimalIndex].Replace(".", string.Empty, StringComparison.Ordinal).Replace(",", string.Empty, StringComparison.Ordinal);

            return $"{integer}.{number[(decimalIndex + 1)..]}";
        }

        var separator = lastDot >= 0 ? '.' : ',';
        var index = Math.Max(lastDot, lastComma);

        if (index < 0)
        {
            return number;
        }

        var occurrences = number.Count(c => c == separator);
        var integerPart = number[..index];
        var fraction = number[(index + 1)..];
        var thousands = occurrences > 1 || fraction.Length == 3 && integerPart.Length is >= 1 and <= 3 && integerPart != "0";

        return thousands ? number.Replace(separator.ToString(), string.Empty, StringComparison.Ordinal) : $"{integerPart}.{fraction}";
    }

    [GeneratedRegex(@"[^\d.,+\-]")]
    private static partial Regex NotNumberChars();

    [GeneratedRegex(@"(?<![\d])(?:(?<iy>\d{4})-(?<im>\d{2})-(?<id>\d{2})|(?<d>\d{1,2})[./-](?<m>\d{1,2})[./-](?<y>\d{4}|\d{2}))(?![\d])", RegexOptions.None, 250)]
    private static partial Regex DatePattern();

    [GeneratedRegex(@"(?<![\d.])(?<h>\d{1,2}):(?<mi>\d{2})(?::(?<s>\d{2}))?(?![\d])", RegexOptions.None, 250)]
    private static partial Regex TimePattern();

    [GeneratedRegex(@"\b(?:UAH|USD|EUR|PLN|CZK)\b", RegexOptions.IgnoreCase, 250)]
    private static partial Regex CurrencyCodePattern();
}
