namespace Deed.Application.BankConnections.Service;

internal static class BankStrings
{
    internal static string? Truncate(
        string? value,
        int max)
    {
        if (value is null)
        {
            return null;
        }

        var clean = value.Contains('\0') ? value.Replace("\0", string.Empty, StringComparison.Ordinal) : value;

        if (clean.Length <= max)
        {
            return clean;
        }

        var length = max > 0 && char.IsHighSurrogate(clean[max - 1]) ? max - 1 : max;

        return clean[..length];
    }
}
