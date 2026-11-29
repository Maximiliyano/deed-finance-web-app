using Deed.Application.Abstractions.Messaging;

namespace Deed.Application.UserDevices.Commands.Record;

public sealed record RecordUserDeviceCommand(
    string DeviceId,
    string? UserAgent,
    string? IpAddress
) : ICommand;
