using Deed.Application.Exchanges;
using Deed.Application.Goals.Commands.Create;
using Deed.Application.Goals.Responses;
using Deed.Domain.Entities;
using Deed.Domain.Enums;

namespace Deed.Application.Goals;

internal static class GoalExtensions
{
    internal static GoalResponse ToResponse(
        this Goal goal,
        CurrencyConverter converter,
        CurrencyType userCurrency)
        => new(
            goal.Id,
            goal.Title,
            goal.TargetAmount,
            goal.Currency.ToString(),
            goal.CurrentAmount,
            goal.Deadline,
            goal.Note,
            goal.IsCompleted,
            goal.OrderIndex,
            converter.Convert(goal.TargetAmount - goal.CurrentAmount, goal.Currency, userCurrency)
        );

    internal static IEnumerable<GoalResponse> ToResponses(
        this IEnumerable<Goal> goals,
        CurrencyConverter converter,
        CurrencyType userCurrency)
        => goals.Select(g => g.ToResponse(converter, userCurrency));

    internal static Goal ToEntity(this CreateGoalCommand cmd)
        => new()
        {
            Title = cmd.Title.Trim(),
            TargetAmount = cmd.TargetAmount,
            Currency = Enum.Parse<CurrencyType>(cmd.Currency),
            CurrentAmount = cmd.CurrentAmount,
            Deadline = cmd.Deadline,
            Note = cmd.Note?.Trim(),
        };
}
