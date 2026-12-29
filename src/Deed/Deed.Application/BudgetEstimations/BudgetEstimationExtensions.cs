using Deed.Application.BudgetEstimations.Commands.Create;
using Deed.Application.BudgetEstimations.Commands.Update;
using Deed.Application.BudgetEstimations.Responses;
using Deed.Application.Exchanges;
using Deed.Domain.Entities;
using Deed.Domain.Enums;

namespace Deed.Application.BudgetEstimations;

internal static class BudgetEstimationExtensions
{
    private const int PercentMax = 100;

    internal static BudgetEstimationResponse ToResponse(
        this BudgetEstimation est,
        CurrencyConverter converter,
        CurrencyType userCurrency,
        decimal totalCapital)
    {
        var inUserCurrency = converter.Convert(est.BudgetAmount, est.BudgetCurrency, userCurrency);
        var capital = est.Capital;

        return new(
            est.Id,
            est.Description,
            est.BudgetAmount,
            est.BudgetCurrency.ToString(),
            est.CapitalId,
            est.Capital?.Name,
            est.Capital?.Balance ?? 0m,
            est.OrderIndex,
            est.IsCompleted,
            est.PlannedFor,
            est.RepeatMonthly,
            est.IsCancelled,
            est.GoalId,
            inUserCurrency,
            capital?.Currency.ToString(),
            capital is null ? null : capital.Balance - converter.Convert(est.BudgetAmount, est.BudgetCurrency, capital.Currency),
            totalCapital > 0 ? (int)Math.Min(PercentMax, Math.Round(inUserCurrency / totalCapital * PercentMax, MidpointRounding.AwayFromZero)) : 0
        );
    }

    internal static IEnumerable<BudgetEstimationResponse> ToResponses(
        this IEnumerable<BudgetEstimation> list,
        CurrencyConverter converter,
        CurrencyType userCurrency,
        decimal totalCapital)
        => list.Select(e => e.ToResponse(converter, userCurrency, totalCapital));

    internal static BudgetEstimation ToEntity(this CreateBudgetEstimationCommand cmd)
        => new()
        {
            Description = cmd.Description.Trim(),
            BudgetAmount = cmd.BudgetAmount,
            BudgetCurrency = Enum.Parse<CurrencyType>(cmd.BudgetCurrency),
            CapitalId = cmd.CapitalId,
            PlannedFor = cmd.PlannedFor ?? DateTimeOffset.UtcNow,
            RepeatMonthly = cmd.RepeatMonthly,
            GoalId = cmd.GoalId
        };

    internal static void ApplyUpdate(
        this BudgetEstimation est,
        UpdateBudgetEstimationCommand cmd)
    {
        est.Description = cmd.Description.Trim();
        est.BudgetAmount = cmd.BudgetAmount;
        est.BudgetCurrency = Enum.Parse<CurrencyType>(cmd.BudgetCurrency);
        est.CapitalId = cmd.CapitalId;
        est.IsCompleted = cmd.IsCompleted;
        est.PlannedFor = cmd.PlannedFor ?? est.PlannedFor;
        est.RepeatMonthly = cmd.RepeatMonthly ?? est.RepeatMonthly;
        est.IsCancelled = cmd.ResolveCancelled(est.IsCancelled);
    }

    internal static bool ResolveCancelled(
        this UpdateBudgetEstimationCommand cmd,
        bool current)
        => cmd.IsCancelled ?? !cmd.IsCompleted && current;
}
