using Deed.Application.Abstractions;
using Deed.Domain.Entities;

namespace Deed.Application.BudgetEstimations.Specifications;

internal sealed class RecurringBudgetEstimationsSpecification : BaseSpecification<BudgetEstimation>
{
    public RecurringBudgetEstimationsSpecification(DateTimeOffset now)
        : base(e => e.RepeatMonthly && e.PlannedFor < now)
    {
        Tracking = true;
        ApplyOrderBy(e => e.Id);
    }
}
