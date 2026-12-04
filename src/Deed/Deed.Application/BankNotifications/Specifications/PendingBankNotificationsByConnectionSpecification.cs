using Deed.Application.Abstractions;
using Deed.Domain.Entities;
using Deed.Domain.Enums;

namespace Deed.Application.BankNotifications.Specifications;

internal sealed class PendingBankNotificationsByConnectionSpecification : BaseSpecification<BankNotification>
{
    public PendingBankNotificationsByConnectionSpecification(
        string createdBy,
        int connectionId,
        DateTimeOffset? createdSince = null,
        bool tracking = false)
        : base(n =>
            n.CreatedBy == createdBy &&
            n.BankConnectionId == connectionId &&
            n.Kind == BankNotificationKind.Transaction &&
            n.ImportStatus == BankImportStatus.Pending &&
            (createdSince == null || n.CreatedAt >= createdSince))
    {
        Tracking = tracking;
        ApplyOrderBy(n => n.OccurredAt);
    }
}
