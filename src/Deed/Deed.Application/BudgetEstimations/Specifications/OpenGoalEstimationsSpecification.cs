using Deed.Application.Abstractions;
using Deed.Domain.Entities;

namespace Deed.Application.BudgetEstimations.Specifications;

internal sealed class OpenGoalEstimationsSpecification : BaseSpecification<BudgetEstimation>
{
    public OpenGoalEstimationsSpecification(
        int goalId,
        string createdBy)
        : base(e =>
            e.GoalId == goalId &&
            e.CreatedBy == createdBy &&
            !e.IsCompleted &&
            !e.IsCancelled)
    {
        Tracking = true;
        ApplyOrderBy(e => e.PlannedFor);
    }
}
