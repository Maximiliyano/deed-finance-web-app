using Deed.Application.BudgetEstimations.Specifications;
using Deed.Application.UserSettings;
using Deed.Domain.Entities;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using Serilog;

namespace Deed.Application.BudgetEstimations.Recurring;

internal sealed class RecurringBudgetEstimationService(
    IBudgetEstimationRepository repository,
    IUserSettingsRepository userSettingsRepository,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider)
    : IRecurringBudgetEstimationService
{
    public async Task<int> CreateDueAsync(CancellationToken cancellationToken)
    {
        var now = dateTimeProvider.UtcNow;

        var sources = (await repository
            .GetAllAsync(new RecurringBudgetEstimationsSpecification(now), cancellationToken)
            .ConfigureAwait(false)).ToList();

        var zones = new Dictionary<string, TimeZoneInfo>();
        var created = 0;

        foreach (var source in sources)
        {
            if (!zones.TryGetValue(source.CreatedBy, out var zone))
            {
                var settings = await userSettingsRepository.GetAsync(source.CreatedBy, cancellationToken).ConfigureAwait(false);

                zone = UserTimeZone.Resolve(settings?.TimeZoneId);
                zones[source.CreatedBy] = zone;
            }

            if (NextOccurrence(source.PlannedFor, now, zone) is not { } plannedFor)
            {
                continue;
            }

            repository.Create(new BudgetEstimation
            {
                Description = source.Description,
                BudgetAmount = source.BudgetAmount,
                BudgetCurrency = source.BudgetCurrency,
                CapitalId = source.CapitalId,
                OrderIndex = source.OrderIndex,
                PlannedFor = plannedFor,
                RepeatMonthly = true,
                CreatedBy = source.CreatedBy
            });

            source.RepeatMonthly = false;
            created++;
        }

        if (created > 0)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            Log.Information("Recurring budget estimations: {Count} created for the new month", created);
        }

        return created;
    }

    internal static DateTimeOffset? NextOccurrence(
        DateTimeOffset plannedFor,
        DateTimeOffset now,
        TimeZoneInfo zone)
    {
        var planned = TimeZoneInfo.ConvertTime(plannedFor, zone);
        var current = TimeZoneInfo.ConvertTime(now, zone);

        if (planned.Year * 12 + planned.Month >= current.Year * 12 + current.Month)
        {
            return null;
        }

        var day = Math.Min(planned.Day, DateTime.DaysInMonth(current.Year, current.Month));
        var local = new DateTime(current.Year, current.Month, day, planned.Hour, planned.Minute, planned.Second, DateTimeKind.Unspecified);

        return new DateTimeOffset(local, zone.GetUtcOffset(local));
    }
}
