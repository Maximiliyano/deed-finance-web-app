using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.Capitals.Specifications;
using Deed.Application.TransferRequests.Specifications;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.TransferRequests.Commands.Accept;

internal sealed class AcceptTransferRequestCommandHandler(
    IUser user,
    ICapitalRepository capitalRepository,
    ITransferRequestRepository requestRepository,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<AcceptTransferRequestCommand>
{
    public async Task<Result> Handle(
        AcceptTransferRequestCommand command,
        CancellationToken cancellationToken)
    {
        var request = await requestRepository
            .GetAsync(new PendingTransferRequestByIdSpecification(command.Id, user.Id, asRecipient: true), cancellationToken)
            .ConfigureAwait(false);

        if (request is null)
        {
            return Result.Failure(DomainErrors.TransferRequest.NotFound);
        }

        var destination = await capitalRepository
            .GetAsync(new CapitalByIdSpecification(command.CapitalId, user.Id, tracking: true), cancellationToken)
            .ConfigureAwait(false);

        if (destination is null)
        {
            return Result.Failure(DomainErrors.General.NotFound("capital"));
        }

        if (destination.IsManaged)
        {
            return Result.Failure(DomainErrors.Capital.Managed);
        }

        if (destination.Currency != request.Currency)
        {
            return Result.Failure(DomainErrors.TransferRequest.CurrencyMismatch);
        }

        destination.Balance += request.Amount;

        request.Status = TransferRequestStatus.Accepted;
        request.DestinationCapitalId = destination.Id;
        request.ResolvedAt = dateTimeProvider.UtcNow;

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Information("Transfer request {Id} accepted into capital {Capital}", request.Id, destination.Id);

        return Result.Success();
    }
}
