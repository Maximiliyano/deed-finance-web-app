using System.Globalization;
using System.Text.RegularExpressions;

namespace Deed.Application.Statements;

internal static partial class StatementValues
{
    internal static bool TryParseAmount(string text, out decimal value, out string? currency)
    {
        value = 0m;
        currency = FindCurrency(text);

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

    internal static bool TryParseDate(string text, out DateTimeOffset value)
    {
        value = default;
        var match = DatePattern().Match(text);
        int day;
        int month;
        int year;

        if (match.Success)
        {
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
        }
        else
        {
            return false;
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

    internal static bool TryParseTime(string text, out TimeSpan value)
    {
        value = default;
        var time = TimePattern().Match(text);

        if (!time.Success)
        {
            return false;
        }

        var hour = int.Parse(time.Groups["h"].Value, CultureInfo.InvariantCulture);
        var minute = int.Parse(time.Groups["mi"].Value, CultureInfo.InvariantCulture);
        var second = time.Groups["s"].Success ? int.Parse(time.Groups["s"].Value, CultureInfo.InvariantCulture) : 0;

        if (hour > 23 || minute > 59 || second > 59)
        {
            return false;
        }

        value = new TimeSpan(hour, minute, second);

        return true;
    }

    internal static bool IsDateToken(string text) => DateTokenPattern().IsMatch(text);

    internal static bool IsTimeToken(string text) => TimeTokenPattern().IsMatch(text);

    internal static IReadOnlyList<decimal> FindAmounts(string text)
        => [.. MoneyPattern().Matches(text)
            .Select(m => TryParseAmount(m.Value, out var number, out _) ? (decimal?)number : null)
            .Where(n => n is not null)
            .Select(n => n!.Value)];

    internal static string? FindIban(string text)
    {
        var match = IbanPattern().Match(text);

        return match.Success ? match.Value : null;
    }

    internal static string? FindCurrency(string text)
    {
        var code = CurrencyCodePattern().Match(text);

        if (code.Success)
        {
            return code.Value.ToUpperInvariant();
        }

        if (text.Contains('₴', StringComparison.Ordinal) || text.Contains("грн", StringComparison.OrdinalIgnoreCase))
        {
            return "UAH";
        }

        if (text.Contains('$', StringComparison.Ordinal))
        {
            return "USD";
        }

        if (text.Contains('€', StringComparison.Ordinal))
        {
            return "EUR";
        }

        if (text.Contains("zł", StringComparison.OrdinalIgnoreCase))
        {
            return "PLN";
        }

        return text.Contains("kč", StringComparison.OrdinalIgnoreCase) ? "CZK" : null;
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

    [GeneratedRegex(@"[+\-\u2212\u2013\u2014]?\s?\d[\d\s\u00A0\u202F]*[.,]\d{2}(?!\d)", RegexOptions.None, 250)]
    private static partial Regex MoneyPattern();

    [GeneratedRegex(@"^(?:\d{4}-\d{2}-\d{2}|\d{1,2}[./-]\d{1,2}[./-](?:\d{4}|\d{2}))$", RegexOptions.None, 250)]
    private static partial Regex DateTokenPattern();

    [GeneratedRegex(@"^\d{1,2}:\d{2}(?::\d{2})?$", RegexOptions.None, 250)]
    private static partial Regex TimeTokenPattern();

    [GeneratedRegex(@"\bUA\d{27}\b", RegexOptions.None, 250)]
    private static partial Regex IbanPattern();

    [GeneratedRegex(@"\b(?:UAH|USD|EUR|PLN|CZK)\b", RegexOptions.IgnoreCase, 250)]
    private static partial Regex CurrencyCodePattern();
}
