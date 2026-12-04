using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.Capitals.Specifications;
using Deed.Application.Transfers.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.Transfers.Commands.Update;

internal sealed class UpdateTransferCommandHandler(
    ITransferRepository transferRepository,
    ICapitalRepository capitalRepository,
    IUnitOfWork unitOfWork,
    IUser user)
    : ICommandHandler<UpdateTransferCommand>
{
    public async Task<Result> Handle(
        UpdateTransferCommand command,
        CancellationToken cancellationToken)
    {
        if (command.SourceCapitalId == command.DestinationCapitalId)
        {
            return Result.Failure(DomainErrors.HttpClient.InvalidOperation);
        }

        var transfer = await transferRepository
            .GetAsync(new TransferByIdSpecification(command.Id, user.Id, tracking: true), cancellationToken)
            .ConfigureAwait(false);

        if (transfer is null)
        {
            return Result.Failure(DomainErrors.General.NotFound("transfer"));
        }

        if (HasNoChanges(command, transfer))
        {
            return Result.Success();
        }

        var capitals = new Dictionary<int, Capital>();

        foreach (var id in new[]
                 {
                     transfer.SourceCapitalId, transfer.DestinationCapitalId,
                     command.SourceCapitalId, command.DestinationCapitalId
                 }.Distinct())
        {
            var capital = await capitalRepository
                .GetAsync(new CapitalByIdSpecification(id, user.Id, tracking: true), cancellationToken)
                .ConfigureAwait(false);

            if (capital is not null)
            {
                capitals[id] = capital;
            }
        }

        if (capitals.Values.Any(c => c.IsManaged))
        {
            return Result.Failure(DomainErrors.Capital.Managed);
        }

        if (!capitals.TryGetValue(command.SourceCapitalId, out var source))
        {
            return Result.Failure(DomainErrors.General.NotFound("source capital"));
        }

        if (!capitals.TryGetValue(command.DestinationCapitalId, out var destination))
        {
            return Result.Failure(DomainErrors.General.NotFound("destination capital"));
        }

        if (capitals.TryGetValue(transfer.SourceCapitalId, out var previousSource))
        {
            previousSource.Balance += transfer.Amount;
        }

        if (capitals.TryGetValue(transfer.DestinationCapitalId, out var previousDestination))
        {
            previousDestination.Balance -= transfer.DestinationAmount;
        }

        source.Balance -= command.Amount;
        destination.Balance += command.DestinationAmount;

        transfer.SourceCapitalId = command.SourceCapitalId;
        transfer.DestinationCapitalId = command.DestinationCapitalId;
        transfer.Amount = command.Amount;
        transfer.DestinationAmount = command.DestinationAmount;

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Information("Transfer {Id} updated: {Amount} from {Source} to {Dest}",
            command.Id, command.Amount, command.SourceCapitalId, command.DestinationCapitalId);

        return Result.Success();
    }

    private static bool HasNoChanges(
        UpdateTransferCommand command,
        Transfer transfer) =>
        transfer.SourceCapitalId == command.SourceCapitalId &&
        transfer.DestinationCapitalId == command.DestinationCapitalId &&
        transfer.Amount == command.Amount &&
        transfer.DestinationAmount == command.DestinationAmount;
}
