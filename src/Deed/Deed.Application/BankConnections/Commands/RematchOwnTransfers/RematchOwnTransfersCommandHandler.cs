using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.BankConnections.Specifications;
using Deed.Application.BankNotifications.Import;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;
using Deed.Domain.Results;

namespace Deed.Application.BankConnections.Commands.RematchOwnTransfers;

internal sealed class RematchOwnTransfersCommandHandler(
    IUser user,
    IBankConnectionRepository connectionRepository,
    IBankHistoryCapitalImporter historyImporter)
    : ICommandHandler<RematchOwnTransfersCommand, int>
{
    public async Task<Result<int>> Handle(RematchOwnTransfersCommand command, CancellationToken cancellationToken)
    {
        var connections = (await connectionRepository
            .GetAllAsync(new BankConnectionByUserSpecification(user.Id), cancellationToken)
            .ConfigureAwait(false))
            .Where(c => c.Status == BankConnectionStatus.Active && !c.IsExcluded && c.CapitalId is not null)
            .ToList();

        var transfers = 0;

        foreach (var connection in connections)
        {
            var result = await historyImporter.RematchAsync(connection, cancellationToken).ConfigureAwait(false);

            transfers += result.Transfers + result.Linked;
        }

        return Result.Success(transfers);
    }
}
