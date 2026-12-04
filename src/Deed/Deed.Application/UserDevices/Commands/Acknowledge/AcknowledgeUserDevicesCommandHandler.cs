using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.UserDevices.Specifications;
using Deed.Domain.Repositories;
using Deed.Domain.Results;

namespace Deed.Application.UserDevices.Commands.Acknowledge;

internal sealed class AcknowledgeUserDevicesCommandHandler(
    IUser user,
    IUserDeviceRepository repository,
    IUnitOfWork unitOfWork)
    : ICommandHandler<AcknowledgeUserDevicesCommand>
{
    public async Task<Result> Handle(
        AcknowledgeUserDevicesCommand command,
        CancellationToken cancellationToken)
    {
        var devices = (await repository
            .GetAllAsync(new NewUserDevicesSpecification(user.Id), cancellationToken)
            .ConfigureAwait(false)).ToList();

        if (devices.Count == 0)
        {
            return Result.Success();
        }

        foreach (var device in devices)
        {
            device.IsAcknowledged = true;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}
