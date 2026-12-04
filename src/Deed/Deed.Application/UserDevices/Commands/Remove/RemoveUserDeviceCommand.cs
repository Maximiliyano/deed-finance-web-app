using Deed.Application.Abstractions.Messaging;

namespace Deed.Application.UserDevices.Commands.Remove;

public sealed record RemoveUserDeviceCommand(
    int Id,
    string? CurrentDeviceId) : ICommand;
