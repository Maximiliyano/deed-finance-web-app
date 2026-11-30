namespace Deed.Application.TransferRequests;

internal static class EmailMasker
{
    private const int VisibleLocalChars = 2;

    internal static string? Mask(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return null;
        }

        var value = email.Trim();
        var at = value.IndexOf('@', StringComparison.Ordinal);

        if (at <= 0)
        {
            return value.Length <= VisibleLocalChars ? value : $"{value[..VisibleLocalChars]}***";
        }

        var local = value[..at];
        var visible = local.Length <= VisibleLocalChars ? local[..1] : local[..VisibleLocalChars];

        return $"{visible}***{value[at..]}";
    }
}
