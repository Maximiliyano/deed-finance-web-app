namespace Deed.Application.BankConnections.Service;

internal static class BankStrings
{
    internal static string? Truncate(
        string? value,
        int max)
        => value is null || value.Length <= max ? value : value[..max];
}
