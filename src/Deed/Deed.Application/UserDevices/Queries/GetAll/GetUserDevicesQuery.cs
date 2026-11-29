using Deed.Application.Abstractions.Messaging;
using Deed.Application.UserDevices.Responses;

namespace Deed.Application.UserDevices.Queries.GetAll;

public sealed record GetUserDevicesQuery(string? CurrentDeviceId) : IQuery<IReadOnlyList<UserDeviceResponse>>;
