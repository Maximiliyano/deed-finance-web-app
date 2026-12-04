using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.UserDevices.Responses;
using Deed.Application.UserDevices.Specifications;
using Deed.Domain.Repositories;
using Deed.Domain.Results;

namespace Deed.Application.UserDevices.Queries.GetAll;

internal sealed class GetUserDevicesQueryHandler(
    IUser user,
    IUserDeviceRepository repository)
    : IQueryHandler<GetUserDevicesQuery, IReadOnlyList<UserDeviceResponse>>
{
    public async Task<Result<IReadOnlyList<UserDeviceResponse>>> Handle(
        GetUserDevicesQuery query,
        CancellationToken cancellationToken)
    {
        var devices = await repository
            .GetAllAsync(new UserDevicesByUserSpecification(user.Id), cancellationToken)
            .ConfigureAwait(false);

        var currentKey = UserDeviceKey.HashOrNull(query.CurrentDeviceId);

        IReadOnlyList<UserDeviceResponse> response = [.. devices.Select(d => d.ToResponse(currentKey))];

        return Result.Success(response);
    }
}
