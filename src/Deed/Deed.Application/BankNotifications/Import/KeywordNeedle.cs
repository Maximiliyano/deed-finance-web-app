namespace Deed.Application.BankNotifications.Import;

internal readonly record struct KeywordNeedle(
    string Value,
    bool Prefix)
{
    internal static KeywordNeedle Create(string keyword)
    {
        var prefix = keyword.EndsWith('*');
        var normalized = BankCategoryResolver.Normalize(prefix ? keyword[..^1] : keyword);

        return new KeywordNeedle(prefix ? normalized.TrimEnd() : normalized, prefix);
    }

    internal bool Matches(string normalizedText)
        => normalizedText.Contains(Value, StringComparison.Ordinal);
}
