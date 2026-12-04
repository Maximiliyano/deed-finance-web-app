using Deed.Application.Capitals.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;

namespace Deed.Application.BankNotifications.Import;

internal sealed class BankTransferImporter(
    ICapitalRepository capitalRepository,
    BankCountedRecordRemover recordRemover,
    ITransferRepository transferRepository)
    : IBankTransferImporter
{
    public async Task<Result> ImportAsync(
        BankConnection connection,
        BankNotification notification,
        int otherCapitalId,
        decimal? otherAmount,
        CancellationToken cancellationToken)
    {
        if (notification.Kind != BankNotificationKind.Transaction
            || notification.Direction == BankTransactionDirection.None
            || notification.ImportStatus is not (BankImportStatus.Pending or BankImportStatus.Imported))
        {
            return Result.Failure(DomainErrors.Bank.NotPending);
        }

        if (connection.CapitalId is not { } capitalId)
        {
            return Result.Failure(DomainErrors.Bank.CapitalNotLinked);
        }

        if (otherCapitalId == capitalId)
        {
            return Result.Failure(DomainErrors.HttpClient.InvalidOperation);
        }

        var bankCapital = await capitalRepository
            .GetAsync(new CapitalByIdSpecification(capitalId, notification.CreatedBy, tracking: true), cancellationToken)
            .ConfigureAwait(false);

        if (bankCapital is null)
        {
            return Result.Failure(DomainErrors.General.NotFound("capital"));
        }

        var other = await capitalRepository
            .GetAsync(new CapitalByIdSpecification(otherCapitalId, notification.CreatedBy, tracking: true), cancellationToken)
            .ConfigureAwait(false);

        if (other is null)
        {
            return Result.Failure(DomainErrors.General.NotFound("capital"));
        }

        if (other.IsManaged)
        {
            return Result.Failure(DomainErrors.Capital.Managed);
        }

        if (!Enum.TryParse<CurrencyType>(notification.Currency, true, out var currency) || currency != bankCapital.Currency)
        {
            return Result.Failure(DomainErrors.Bank.CurrencyMismatch);
        }

        var incoming = notification.Direction == BankTransactionDirection.Incoming;

        if (!incoming && bankCapital.OnlyForSavings || incoming && other.OnlyForSavings)
        {
            return Result.Failure(DomainErrors.Capital.ForSavingsOnly);
        }

        if (otherAmount is null && other.Currency != bankCapital.Currency)
        {
            return Result.Failure(DomainErrors.Bank.OtherAmountRequired);
        }

        var otherSide = otherAmount ?? notification.Amount;

        if (otherSide <= 0)
        {
            return Result.Failure(DomainErrors.Bank.OtherAmountRequired);
        }

        if (notification.ImportStatus == BankImportStatus.Imported
            && !await recordRemover.RemoveAsync(notification, bankCapital, incoming, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure(DomainErrors.Bank.NotConvertible);
        }

        if (incoming)
        {
            bankCapital.Balance += notification.Amount;
            other.Balance -= otherSide;
        }
        else
        {
            bankCapital.Balance -= notification.Amount;
            other.Balance += otherSide;
        }

        transferRepository.Create(new Transfer
        {
            Amount = incoming ? otherSide : notification.Amount,
            DestinationAmount = incoming ? notification.Amount : otherSide,
            SourceCapitalId = incoming ? other.Id : bankCapital.Id,
            DestinationCapitalId = incoming ? bankCapital.Id : other.Id,
            BankExternalId = notification.ExternalId,
            CreatedBy = notification.CreatedBy
        });

        notification.ImportStatus = BankImportStatus.Imported;

        return Result.Success();
    }
}
