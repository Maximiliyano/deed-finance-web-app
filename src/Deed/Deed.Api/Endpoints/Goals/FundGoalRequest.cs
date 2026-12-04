using MediatR;

namespace Deed.Api.Endpoints.Goals;

internal sealed record FundGoalRequest(
    int CapitalId,
    decimal Amount,
    decimal GoalAmount);
