using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.UserDevices.Specifications;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;

namespace Deed.Application.UserDevices.Commands.Remove;

internal sealed class RemoveUserDeviceCommandHandler(
    IUser user,
    IUserDeviceRepository repository,
    IUnitOfWork unitOfWork)
    : ICommandHandler<RemoveUserDeviceCommand>
{
    public async Task<Result> Handle(
        RemoveUserDeviceCommand command,
        CancellationToken cancellationToken)
    {
        var device = await repository
            .GetAsync(new UserDeviceByIdSpecification(command.Id, user.Id), cancellationToken)
            .ConfigureAwait(false);

        if (device is null)
        {
            return Result.Failure(DomainErrors.UserDevice.NotFound);
        }

        if (device.DeviceKey == UserDeviceKey.HashOrNull(command.CurrentDeviceId))
        {
            return Result.Failure(DomainErrors.UserDevice.CurrentDevice);
        }

        repository.Delete(device);

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}
