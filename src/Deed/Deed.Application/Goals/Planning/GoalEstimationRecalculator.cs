using Deed.Application.BudgetEstimations.Specifications;
using Deed.Application.UserSettings;
using Deed.Domain.Entities;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;

namespace Deed.Application.Goals.Planning;

internal sealed class GoalEstimationRecalculator(
    IBudgetEstimationRepository repository,
    IUserSettingsRepository userSettingsRepository,
    IDateTimeProvider dateTimeProvider)
    : IGoalEstimationRecalculator
{
    internal const int MaxMonths = 60;

    private const int MonthsPerYear = 12;
    private const decimal CentsPerUnit = 100m;

    public async Task<int> RecalculateAsync(
        Goal goal,
        string userId,
        CancellationToken cancellationToken)
    {
        if (goal.IsCompleted || goal.Deadline is not { } deadline)
        {
            return 0;
        }

        var linked = await repository
            .GetAllAsync(new OpenGoalEstimationsSpecification(goal.Id, userId), cancellationToken)
            .ConfigureAwait(false);

        var settings = await userSettingsRepository.GetAsync(userId, cancellationToken).ConfigureAwait(false);
        var zone = UserTimeZone.Resolve(settings?.TimeZoneId);
        var currentMonth = MonthIndex(TimeZoneInfo.ConvertTime(dateTimeProvider.UtcNow, zone));

        var open = linked
            .Select(estimation => (Estimation: estimation, Local: TimeZoneInfo.ConvertTime(estimation.PlannedFor, zone)))
            .Where(item => MonthIndex(item.Local) >= currentMonth)
            .OrderBy(item => item.Estimation.PlannedFor)
            .ToList();

        if (open.Count == 0)
        {
            return 0;
        }

        var first = open[0];
        var firstMonth = MonthIndex(first.Local);
        var months = Math.Clamp(MonthIndex(TimeZoneInfo.ConvertTime(deadline, zone)) - firstMonth + 1, 1, MaxMonths);
        var amount = MonthlyAmount(goal, months);
        var changes = 0;

        for (var index = 0; index < months; index++)
        {
            var month = firstMonth + index;
            var existing = open
                .Where(item => MonthIndex(item.Local) == month)
                .Select(item => item.Estimation)
                .FirstOrDefault();

            if (existing is null)
            {
                repository.Create(new BudgetEstimation
                {
                    Description = first.Estimation.Description,
                    BudgetAmount = amount,
                    BudgetCurrency = goal.Currency,
                    CapitalId = first.Estimation.CapitalId,
                    OrderIndex = first.Estimation.OrderIndex,
                    PlannedFor = PlannedFor(month, first.Local, zone, index == months - 1 ? deadline : null),
                    GoalId = goal.Id,
                    CreatedBy = userId
                });
                changes++;
                continue;
            }

            if (existing.BudgetAmount != amount || existing.BudgetCurrency != goal.Currency)
            {
                existing.BudgetAmount = amount;
                existing.BudgetCurrency = goal.Currency;
                changes++;
            }
        }

        foreach (var item in open.Where(item => MonthIndex(item.Local) >= firstMonth + months))
        {
            repository.Delete(item.Estimation);
            changes++;
        }

        return changes;
    }

    internal static decimal MonthlyAmount(
        Goal goal,
        int months)
    {
        var remaining = Math.Max(goal.TargetAmount - goal.CurrentAmount, 0m);

        return Math.Ceiling(remaining / Math.Max(months, 1) * CentsPerUnit) / CentsPerUnit;
    }

    private static int MonthIndex(DateTimeOffset local) => local.Year * MonthsPerYear + local.Month - 1;

    private static DateTimeOffset PlannedFor(
        int month,
        DateTimeOffset template,
        TimeZoneInfo zone,
        DateTimeOffset? lastDeadline)
    {
        var year = month / MonthsPerYear;
        var monthNumber = month % MonthsPerYear + 1;
        var day = Math.Min(template.Day, DateTime.DaysInMonth(year, monthNumber));
        var local = new DateTime(year, monthNumber, day, template.Hour, template.Minute, template.Second, DateTimeKind.Unspecified);
        var planned = new DateTimeOffset(local, zone.GetUtcOffset(local));

        if (lastDeadline is not { } deadline)
        {
            return planned;
        }

        var deadlineDay = TimeZoneInfo.ConvertTime(deadline, zone).Date;

        return local.Date > deadlineDay && deadlineDay >= template.Date ? deadline : planned;
    }
}
