using Deed.Application.BankNotifications.Responses;

namespace Deed.Application.Abstractions.Services;

public interface IBankNotificationPublisher
{
    Task PublishAsync(
        string userId,
        IReadOnlyList<BankNotificationResponse> notifications,
        CancellationToken cancellationToken);
}
