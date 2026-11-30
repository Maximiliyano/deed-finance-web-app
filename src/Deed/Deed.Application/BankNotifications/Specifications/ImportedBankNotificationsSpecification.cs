using Deed.Application.Abstractions;
using Deed.Domain.Entities;
using Deed.Domain.Enums;

namespace Deed.Application.BankNotifications.Specifications;

internal sealed class ImportedBankNotificationsSpecification : BaseSpecification<BankNotification>
{
    public ImportedBankNotificationsSpecification(string createdBy, int connectionId)
        : base(n =>
            n.CreatedBy == createdBy &&
            n.BankConnectionId == connectionId &&
            n.Kind == BankNotificationKind.Transaction &&
            n.Direction != BankTransactionDirection.None &&
            n.Type != BankTransactionType.Exchange &&
            n.Amount > 0 &&
            n.ImportStatus == BankImportStatus.Imported)
    {
        Tracking = true;
        ApplyOrderBy(n => n.OccurredAt);
    }
}
