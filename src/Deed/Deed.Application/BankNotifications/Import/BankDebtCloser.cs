using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Results;

namespace Deed.Application.BankNotifications.Import;

internal sealed class BankDebtCloser(BankCountedRecords records)
{
    internal async Task<Result> RepayAsync(
        BankNotification notification,
        Capital capital,
        Debt debt,
        CancellationToken cancellationToken)
    {
        if (!notification.IsConvertible())
        {
            return Result.Failure(DomainErrors.Bank.NotPending);
        }

        var closes = notification.Direction == BankTransactionDirection.Incoming ? DebtDirection.Lent : DebtDirection.Borrowed;

        if (debt.IsPaid || debt.Direction != closes)
        {
            return Result.Failure(DomainErrors.Debt.NotRepayable);
        }

        if (!string.Equals(debt.Currency.ToString(), notification.Currency, StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure(DomainErrors.Bank.CurrencyMismatch);
        }

        if (notification.Amount > debt.Amount - debt.RepaidAmount)
        {
            return Result.Failure(DomainErrors.Debt.RepaymentExceedsRemaining);
        }

        if (notification.CapitalConflict(capital) is { } conflict)
        {
            return Result.Failure(conflict);
        }

        if (notification.ImportStatus == BankImportStatus.Imported
            && !await records.RemoveAsync(notification, capital, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure(DomainErrors.Bank.NotConvertible);
        }

        notification.ApplyTo(capital);

        debt.RepaidAmount += notification.Amount;
        debt.RepaidByExternalId = notification.ExternalId;
        debt.IsPaid = debt.RepaidAmount >= debt.Amount;

        notification.MarkImported();

        return Result.Success();
    }
}
