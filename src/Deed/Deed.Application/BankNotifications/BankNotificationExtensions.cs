using Deed.Application.BankNotifications.Ai;
using Deed.Application.BankNotifications.Import;
using Deed.Application.BankNotifications.Responses;
using Deed.Domain.Entities;
using Deed.Domain.Enums;

namespace Deed.Application.BankNotifications;

internal static class BankNotificationExtensions
{
    internal static BankNotificationResponse ToResponse(
        this BankNotification notification,
        BankCategorySuggestion? suggestion = null,
        bool suggestedByAi = false)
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
            suggestedByAi,
            notification.ImportStatus == BankImportStatus.Pending ? notification.HeldUntil : null);

    internal static IReadOnlyList<BankNotificationResponse> ToResponses(this IEnumerable<BankNotification> notifications)
        => [.. notifications.Select(n => n.ToResponse())];

    internal static async Task<IReadOnlyList<BankNotificationResponse>> ToResponsesAsync(
        this IEnumerable<BankNotification> notifications,
        IBankCategorySuggester suggester,
        IAiCategorySuggestion? ai,
        CancellationToken cancellationToken)
    {
        var responses = new List<BankNotificationResponse>();

        foreach (var notification in notifications)
        {
            BankCategorySuggestion? suggestion = null;
            var byAi = false;

            if (notification.ImportStatus == BankImportStatus.Pending)
            {
                suggestion = await suggester.SuggestAsync(notification, cancellationToken).ConfigureAwait(false);

                if (suggestion is null && ai is not null)
                {
                    suggestion = await ai.SuggestAsync(notification, cancellationToken).ConfigureAwait(false);
                    byAi = suggestion is not null;
                }
            }

            responses.Add(notification.ToResponse(suggestion, byAi));
        }

        return responses;
    }
}
