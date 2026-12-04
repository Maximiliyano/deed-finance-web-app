using Deed.Application.UserDevices.Responses;
using Deed.Domain.Entities;

namespace Deed.Application.UserDevices;

internal static class UserDeviceExtensions
{
    internal static UserDeviceResponse ToResponse(
        this UserDevice device,
        string? currentKey) =>
        new(
            device.Id,
            device.Label,
            device.IpAddress,
            device.FirstSeenAt,
            device.LastSeenAt,
            currentKey is not null && device.DeviceKey == currentKey,
            !device.IsAcknowledged);
}
