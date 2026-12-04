using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.Capitals.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.TransferRequests.Commands.Create;

internal sealed class CreateTransferRequestCommandHandler(
    IUser user,
    ICapitalRepository capitalRepository,
    ITransferRequestRepository requestRepository,
    IUserDirectoryRepository directory,
    IUserSettingsRepository settingsRepository,
    IUnitOfWork unitOfWork)
    : ICommandHandler<CreateTransferRequestCommand, int>
{
    public async Task<Result<int>> Handle(
        CreateTransferRequestCommand command,
        CancellationToken cancellationToken)
    {
        if (command.RecipientUserId == user.Id)
        {
            return Result.Failure<int>(DomainErrors.TransferRequest.SelfRecipient);
        }

        if (!await directory.ExistsAsync(command.RecipientUserId, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure<int>(DomainErrors.TransferRequest.RecipientNotFound);
        }

        var source = await capitalRepository
            .GetAsync(new CapitalByIdSpecification(command.SourceCapitalId, user.Id, tracking: true), cancellationToken)
            .ConfigureAwait(false);

        if (source is null)
        {
            return Result.Failure<int>(DomainErrors.General.NotFound("source capital"));
        }

        if (source.IsManaged)
        {
            return Result.Failure<int>(DomainErrors.Capital.Managed);
        }

        var senderSettings = await settingsRepository.GetAsync(user.Id, cancellationToken).ConfigureAwait(false);
        var recipientSettings = await settingsRepository.GetAsync(command.RecipientUserId, cancellationToken).ConfigureAwait(false);

        var senderEmail = senderSettings?.Email ?? (user.IsImpersonating ? null : user.Email);

        source.Balance -= command.Amount;

        var request = new TransferRequest
        {
            RecipientUserId = command.RecipientUserId,
            SenderLabel = EmailMasker.Mask(senderEmail),
            RecipientLabel = EmailMasker.Mask(recipientSettings?.Email),
            SourceCapitalId = source.Id,
            Amount = command.Amount,
            Currency = source.Currency,
            Note = string.IsNullOrWhiteSpace(command.Note) ? null : command.Note.Trim()
        };

        requestRepository.Create(request);

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Information(
            "Transfer request {Id} created: {Amount} {Currency} from {Sender} to {Recipient}",
            request.Id,
            request.Amount,
            request.Currency,
            user.Id,
            command.RecipientUserId);

        return Result.Success(request.Id);
    }
}
