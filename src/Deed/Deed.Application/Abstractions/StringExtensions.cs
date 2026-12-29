namespace Deed.Application.Abstractions;

internal static class StringExtensions
{
    internal static string? TrimOrNull(this string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
