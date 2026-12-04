using Deed.Domain.Entities;

namespace Deed.Application.BankNotifications.Import;

public interface IBankAutomation
{
    Task<BankAutomationDecision> DecideAsync(
        BankConnection connection,
        BankNotification notification,
        CancellationToken cancellationToken);
}
