using Deed.Application.BankContacts;
using Deed.Domain.Entities;

namespace Deed.Application.BankNotifications.Import;

internal interface IBankPersonImporter
{
    Task<BankAutomationDecision> TryAsync(
        BankConnection connection,
        BankNotification notification,
        BankCounterpartyMatch match,
        CancellationToken cancellationToken);
}
