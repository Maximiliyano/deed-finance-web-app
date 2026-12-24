using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;

namespace Deed.Application.BankNotifications.Import;

internal sealed class BankTransferImporter(
    ICapitalRepository capitalRepository,
    BankCountedRecords records,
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
        if (!notification.IsConvertible())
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

        var bankCapital = await capitalRepository.GetTrackedAsync(capitalId, notification.CreatedBy, cancellationToken).ConfigureAwait(false);

        if (bankCapital is null)
        {
            return Result.Failure(DomainErrors.General.NotFound("capital"));
        }

        var other = await capitalRepository.GetTrackedAsync(otherCapitalId, notification.CreatedBy, cancellationToken).ConfigureAwait(false);

        if (other is null)
        {
            return Result.Failure(DomainErrors.General.NotFound("capital"));
        }

        if (other.IsManaged)
        {
            return Result.Failure(DomainErrors.Capital.Managed);
        }

        if (!notification.IsInCurrencyOf(bankCapital))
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
            && !await records.RemoveAsync(notification, bankCapital, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure(DomainErrors.Bank.NotConvertible);
        }

        notification.ApplyTo(bankCapital);
        other.Balance += incoming ? -otherSide : otherSide;

        transferRepository.Create(new Transfer
        {
            Amount = incoming ? otherSide : notification.Amount,
            DestinationAmount = incoming ? notification.Amount : otherSide,
            SourceCapitalId = incoming ? other.Id : bankCapital.Id,
            DestinationCapitalId = incoming ? bankCapital.Id : other.Id,
            BankExternalId = notification.ExternalId,
            CreatedBy = notification.CreatedBy
        });

        notification.MarkImported();

        return Result.Success();
    }
}
