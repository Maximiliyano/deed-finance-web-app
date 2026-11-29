using Deed.Domain.Entities;
using Deed.Domain.Enums;

namespace Deed.Application.BankNotifications.Import;

internal static class OwnTransferRule
{
    internal static bool IsMatch(BankNotification first, BankNotification second, TimeSpan window)
    {
        if (!AreOpposite(first, second) || !IsEligible(first) || !IsEligible(second))
        {
            return false;
        }

        if ((first.OccurredAt - second.OccurredAt).Duration() > window)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(first.Currency) || string.IsNullOrWhiteSpace(second.Currency))
        {
            return false;
        }

        if (string.Equals(first.Currency, second.Currency, StringComparison.OrdinalIgnoreCase))
        {
            return first.Amount == second.Amount;
        }

        return first.Type == BankTransactionType.Transfer && second.Type == BankTransactionType.Transfer;
    }

    private static bool AreOpposite(BankNotification first, BankNotification second)
        => first.Direction != BankTransactionDirection.None
            && second.Direction != BankTransactionDirection.None
            && first.Direction != second.Direction;

    private static bool IsEligible(BankNotification notification)
        => notification.Kind == BankNotificationKind.Transaction
            && notification.ImportStatus == BankImportStatus.Pending
            && notification.Amount > 0
            && notification.Type is not (BankTransactionType.Exchange or BankTransactionType.Withdrawal);
}
