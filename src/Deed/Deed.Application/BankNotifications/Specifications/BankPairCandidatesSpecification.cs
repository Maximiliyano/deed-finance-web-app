using Deed.Application.Abstractions;
using Deed.Domain.Entities;
using Deed.Domain.Enums;

namespace Deed.Application.BankNotifications.Specifications;

internal sealed class BankPairCandidatesSpecification : BaseSpecification<BankNotification>
{
    public BankPairCandidatesSpecification(
        string createdBy,
        IReadOnlyCollection<int> connectionIds,
        BankTransactionDirection direction,
        decimal amount,
        string? currency,
        DateTimeOffset from,
        DateTimeOffset to)
        : base(n =>
            n.CreatedBy == createdBy &&
            n.Kind == BankNotificationKind.Transaction &&
            n.Direction == direction &&
            n.Amount == amount &&
            n.Currency == currency &&
            n.BankConnectionId != null &&
            connectionIds.Contains(n.BankConnectionId.Value) &&
            (n.ImportStatus == BankImportStatus.Pending || n.ImportStatus == BankImportStatus.Imported) &&
            !n.SkipAutomation &&
            n.OccurredAt >= from &&
            n.OccurredAt <= to)
    {
        Tracking = true;
        ApplyOrderBy(n => n.OccurredAt);
    }
}
