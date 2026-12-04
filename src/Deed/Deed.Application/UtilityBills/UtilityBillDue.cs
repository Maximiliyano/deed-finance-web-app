using Deed.Domain.Entities;

namespace Deed.Application.UtilityBills;

internal sealed record UtilityBillDue(
    UtilityBill Bill,
    DateOnly DueDate,
    int DaysLeft)
{
    internal bool IsOverdue => DaysLeft < 0;
}
