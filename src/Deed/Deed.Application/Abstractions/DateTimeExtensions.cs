namespace Deed.Application.Abstractions;

internal static class DateTimeExtensions
{
    public static DateTimeOffset ToUtcOffset(this DateTime value)
        => new(value.Kind switch
        {
            DateTimeKind.Local => value.ToUniversalTime(),
            DateTimeKind.Utc => value,
            _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
        });
}
