using Deed.Application.Abstractions;
using Deed.Domain.Entities;
using Deed.Domain.Enums;

namespace Deed.Application.BankNotifications.Specifications;

internal sealed class HistoryTransferCandidatesSpecification : BaseSpecification<BankNotification>
{
    public HistoryTransferCandidatesSpecification(
        string createdBy,
        IReadOnlyCollection<int> connectionIds,
        DateTimeOffset from,
        DateTimeOffset to)
        : base(n =>
            n.CreatedBy == createdBy &&
            n.BankConnectionId != null &&
            connectionIds.Contains(n.BankConnectionId.Value) &&
            n.Kind == BankNotificationKind.Transaction &&
            n.Direction != BankTransactionDirection.None &&
            n.ImportStatus != BankImportStatus.Dismissed &&
            n.OccurredAt >= from &&
            n.OccurredAt <= to)
    {
        Tracking = true;
        ApplyOrderBy(n => n.OccurredAt);
    }
}
