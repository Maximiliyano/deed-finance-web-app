namespace Deed.Application.Abstractions.Settings;

public sealed class BackgroundJobsSettings
{
    public required string CronExchangeSchedule { get; init; }

    public required string CronReminderCheckSchedule { get; init; }

    public required string CronBankSyncSchedule { get; init; }

    public required string CronMaintenanceSchedule { get; init; }
}
