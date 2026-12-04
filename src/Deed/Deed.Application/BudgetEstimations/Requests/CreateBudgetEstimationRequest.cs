namespace Deed.Application.BudgetEstimations.Requests;

public sealed record CreateBudgetEstimationRequest(
    string Description,
    decimal BudgetAmount,
    string BudgetCurrency,
    int? CapitalId,
    DateTimeOffset? PlannedFor = null,
    bool RepeatMonthly = false,
    int? GoalId = null
);
