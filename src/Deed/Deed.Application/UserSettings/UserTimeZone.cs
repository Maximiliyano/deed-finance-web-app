namespace Deed.Application.UserSettings;

internal static class UserTimeZone
{
    internal const int MaxLength = 64;

    internal static bool IsKnown(string? timeZoneId)
        => string.IsNullOrWhiteSpace(timeZoneId) || TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId.Trim(), out _);

    internal static TimeZoneInfo Resolve(string? timeZoneId)
        => !string.IsNullOrWhiteSpace(timeZoneId) && TimeZoneInfo.TryFindSystemTimeZoneById(timeZoneId.Trim(), out var zone)
            ? zone
            : TimeZoneInfo.Utc;
}
