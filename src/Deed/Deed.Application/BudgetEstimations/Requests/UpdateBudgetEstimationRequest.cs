namespace Deed.Api.Endpoints.BudgetEstimations;

public sealed record UpdateBudgetEstimationRequest(
    string Description,
    decimal BudgetAmount,
    string BudgetCurrency,
    int? CapitalId,
    bool IsCompleted,
    DateTimeOffset? PlannedFor = null,
    bool? RepeatMonthly = null,
    bool? IsCancelled = null
);
