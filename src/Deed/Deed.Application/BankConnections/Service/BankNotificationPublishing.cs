using Deed.Application.Abstractions.Services;
using Deed.Application.BankNotifications;
using Deed.Application.BankNotifications.Import;
using Deed.Domain.Entities;
using Serilog;

namespace Deed.Application.BankConnections.Service;

internal static class BankNotificationPublishing
{
    internal static async Task PublishSafelyAsync(
        IBankNotificationPublisher publisher,
        IBankCategorySuggester suggester,
        string createdBy,
        List<BankNotification> notifications,
        CancellationToken cancellationToken)
    {
        try
        {
            await publisher.PublishAsync(createdBy, await notifications.ToResponsesAsync(suggester, null, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.Warning(ex, "Failed to push bank notifications to user {User}", createdBy);
        }
    }
}
