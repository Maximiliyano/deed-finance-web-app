using Deed.Application.Abstractions;
using Deed.Domain.Entities;
using Deed.Domain.Enums;

namespace Deed.Application.BankNotifications.Specifications;

internal sealed class BankHistoryImportNotificationsSpecification : BaseSpecification<BankNotification>
{
    public BankHistoryImportNotificationsSpecification(
        string createdBy,
        int connectionId,
        DateTimeOffset? from,
        bool includePending)
        : base(n =>
            n.CreatedBy == createdBy &&
            n.BankConnectionId == connectionId &&
            n.Kind == BankNotificationKind.Transaction &&
            n.Direction != BankTransactionDirection.None &&
            n.Type != BankTransactionType.Exchange &&
            n.Amount > 0 &&
            (n.ImportStatus == BankImportStatus.None || includePending && n.ImportStatus == BankImportStatus.Pending) &&
            (from == null || n.OccurredAt >= from))
    {
        Tracking = true;
        ApplyOrderBy(n => n.OccurredAt);
    }
}
