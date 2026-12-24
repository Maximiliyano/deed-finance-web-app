using Deed.Application.BankNotifications.Import;
using Deed.Application.BankNotifications.Responses;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Results;

namespace Deed.Application.BankNotifications;

internal static class BankNotificationExtensions
{
    internal static BankNotificationResponse ToResponse(
        this BankNotification notification,
        BankCategorySuggestion? suggestion = null)
        => new(
            notification.Id,
            notification.Kind.ToString(),
            notification.Type.ToString(),
            notification.Direction.ToString(),
            notification.Amount,
            notification.Currency,
            notification.Counterparty,
            notification.Purpose,
            notification.AccountLabel,
            notification.OccurredAt,
            notification.IsRead,
            notification.ImportStatus.ToString(),
            notification.BankConnectionId,
            notification.Mcc,
            notification.BalanceAfter,
            suggestion?.Id,
            suggestion?.Name,
            notification.ImportStatus == BankImportStatus.Pending ? notification.HeldUntil : null,
            notification.CounterpartyAccount,
            notification.ImportStatus == BankImportStatus.Pending ? notification.ReviewReason : null);

    internal static IReadOnlyList<BankNotificationResponse> ToResponses(this IEnumerable<BankNotification> notifications)
        => [.. notifications.Select(n => n.ToResponse())];

    internal static bool IsConvertible(this BankNotification notification)
        => notification.Kind == BankNotificationKind.Transaction
            && notification.Direction != BankTransactionDirection.None
            && notification.ImportStatus is BankImportStatus.Pending or BankImportStatus.Imported;

    internal static bool IsInCurrencyOf(
        this BankNotification notification,
        Capital capital)
        => Enum.TryParse<CurrencyType>(notification.Currency, true, out var currency) && currency == capital.Currency;

    internal static Error? CapitalConflict(
        this BankNotification notification,
        Capital capital)
    {
        if (!notification.IsInCurrencyOf(capital))
        {
            return DomainErrors.Bank.CurrencyMismatch;
        }

        return notification.Direction == BankTransactionDirection.Outgoing && capital.OnlyForSavings
            ? DomainErrors.Capital.ForSavingsOnly
            : null;
    }

    internal static void ApplyTo(
        this BankNotification notification,
        Capital capital)
        => capital.Balance += notification.Direction == BankTransactionDirection.Incoming ? notification.Amount : -notification.Amount;

    internal static void MarkImported(this BankNotification notification)
    {
        notification.ImportStatus = BankImportStatus.Imported;
        notification.HeldUntil = null;
        notification.ReviewReason = null;
    }

    internal static async Task<IReadOnlyList<BankNotificationResponse>> ToResponsesAsync(
        this IEnumerable<BankNotification> notifications,
        IBankCategorySuggester suggester,
        CancellationToken cancellationToken)
    {
        var responses = new List<BankNotificationResponse>();

        foreach (var notification in notifications)
        {
            var suggestion = notification.ImportStatus == BankImportStatus.Pending
                ? await suggester.SuggestAsync(notification, cancellationToken).ConfigureAwait(false)
                : null;

            responses.Add(notification.ToResponse(suggestion));
        }

        return responses;
    }
}
