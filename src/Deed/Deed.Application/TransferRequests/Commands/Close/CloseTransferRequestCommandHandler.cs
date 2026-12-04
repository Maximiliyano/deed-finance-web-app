using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.TransferRequests.Specifications;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.TransferRequests.Commands.Close;

internal sealed class CloseTransferRequestCommandHandler(
    IUser user,
    ICapitalRepository capitalRepository,
    ITransferRequestRepository requestRepository,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<CloseTransferRequestCommand>
{
    public async Task<Result> Handle(
        CloseTransferRequestCommand command,
        CancellationToken cancellationToken)
    {
        var request = await requestRepository
            .GetAsync(new PendingTransferRequestByIdSpecification(command.Id, user.Id, command.ByRecipient), cancellationToken)
            .ConfigureAwait(false);

        if (request is null)
        {
            return Result.Failure(DomainErrors.TransferRequest.NotFound);
        }

        var source = await capitalRepository
            .GetAsync(new CapitalForRefundSpecification(request.SourceCapitalId, request.CreatedBy), cancellationToken)
            .ConfigureAwait(false);

        if (source is null)
        {
            Log.Warning("Transfer request {Id} closed but its source capital {Capital} no longer exists", request.Id, request.SourceCapitalId);
        }
        else
        {
            source.Balance += request.Amount;
        }

        request.Status = command.ByRecipient ? TransferRequestStatus.Declined : TransferRequestStatus.Cancelled;
        request.ResolvedAt = dateTimeProvider.UtcNow;

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}
