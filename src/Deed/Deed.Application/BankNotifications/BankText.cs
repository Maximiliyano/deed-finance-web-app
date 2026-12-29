using Deed.Application.BankConnections.Service;

namespace Deed.Application.BankNotifications;

internal static class BankText
{
    internal const int MaxPurposeLength = 255;

    internal static string? Clip(
        string? text,
        int maxLength)
    {
        var trimmed = text?.Trim();

        return string.IsNullOrEmpty(trimmed) ? null : BankStrings.Truncate(trimmed, maxLength);
    }
}
