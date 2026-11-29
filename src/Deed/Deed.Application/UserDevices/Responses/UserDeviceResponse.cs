namespace Deed.Application.UserDevices.Responses;

public sealed record UserDeviceResponse(
    int Id,
    string Label,
    string? IpAddress,
    DateTimeOffset FirstSeenAt,
    DateTimeOffset LastSeenAt,
    bool IsCurrent,
    bool IsNew);
