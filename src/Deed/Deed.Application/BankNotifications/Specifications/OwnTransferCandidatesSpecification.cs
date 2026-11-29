using Deed.Application.Abstractions;
using Deed.Domain.Entities;
using Deed.Domain.Enums;

namespace Deed.Application.BankNotifications.Specifications;

internal sealed class OwnTransferCandidatesSpecification : BaseSpecification<BankNotification>
{
    public OwnTransferCandidatesSpecification(
        string createdBy,
        IReadOnlyCollection<int> connectionIds,
        BankTransactionDirection direction,
        DateTimeOffset from,
        DateTimeOffset to)
        : base(n =>
            n.CreatedBy == createdBy &&
            n.BankConnectionId != null &&
            connectionIds.Contains(n.BankConnectionId.Value) &&
            n.Kind == BankNotificationKind.Transaction &&
            n.Direction == direction &&
            n.ImportStatus == BankImportStatus.Pending &&
            n.OccurredAt >= from &&
            n.OccurredAt <= to)
    {
        Tracking = true;
        ApplyOrderBy(n => n.OccurredAt);
    }
}
