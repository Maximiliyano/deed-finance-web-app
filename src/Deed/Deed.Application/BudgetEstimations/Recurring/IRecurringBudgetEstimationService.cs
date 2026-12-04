namespace Deed.Application.BudgetEstimations.Recurring;

public interface IRecurringBudgetEstimationService
{
    Task<int> CreateDueAsync(CancellationToken cancellationToken);
}
