using Deed.Application.Abstractions.Messaging;

namespace Deed.Application.Goals.Commands.Fund;

public sealed record FundGoalCommand(
    int GoalId,
    int CapitalId,
    decimal Amount,
    decimal GoalAmount)
    : ICommand;
