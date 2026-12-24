namespace Deed.Application.Goals.Requests;

public sealed record FundGoalRequest(
    int CapitalId,
    decimal Amount,
    decimal GoalAmount);
