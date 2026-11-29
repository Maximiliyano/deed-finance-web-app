using Deed.Application.Reminders;
using Deed.Application.UserSettings;
using Deed.Domain.Entities;
using Deed.Domain.Repositories;
using Quartz;
using Serilog;

namespace Deed.Infrastructure.BackgroundJobs.ReminderDigest;

[DisallowConcurrentExecution]
public sealed class ReminderDigestJob(
    IUserSettingsRepository userSettingsRepository,
    IReminderDigestService digestService)
    : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        Log.Information("Job started: {Name}", nameof(ReminderDigestJob));

        var now = DateTimeOffset.UtcNow;
        var windowStart = now.AddMinutes(-15);

        var allSettings = await userSettingsRepository.GetAllWithRemindersEnabledAsync(context.CancellationToken).ConfigureAwait(false);

        Log.Information("Reminder check {Start:u} - {End:u}: {Count} user(s) with a reminder enabled", windowStart, now, allSettings.Count);

        foreach (var settings in allSettings)
        {
            if (string.IsNullOrWhiteSpace(settings.Email))
            {
                Log.Information("Reminders skipped for user {User}: no e-mail address is saved in the settings", settings.CreatedBy);
                continue;
            }

            var request = BuildRequest(settings, windowStart, now);

            if (request is null)
            {
                continue;
            }

            try
            {
                var sent = await digestService.SendAsync(settings, request, now, context.CancellationToken).ConfigureAwait(false);

                Log.Information(
                    "Reminder digest for user {User}: {Outcome} (balance {Balance}, debts {Debts}, utility bills {UtilityBills}, activity {Activity})",
                    settings.CreatedBy,
                    sent ? "sent" : "nothing to send",
                    request.IncludeBalance,
                    request.IncludeDebts,
                    request.IncludeUtilityBills,
                    request.ActivitySince is not null);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Log.Error(ex, "Failed to send reminder digest for user {User}", settings.CreatedBy);
            }
        }

        Log.Information("Job finished: {Name}", nameof(ReminderDigestJob));
    }

    private static ReminderDigestRequest? BuildRequest(UserSettings settings, DateTimeOffset windowStart, DateTimeOffset now)
    {
        var zone = UserTimeZone.Resolve(settings.TimeZoneId);

        var summaryEnabled = settings.EmailNotificationsEnabled;

        var includeBalance = summaryEnabled && settings.BalanceReminderEnabled
            && CronHelper.HasFiredInWindow(settings.BalanceReminderCron, windowStart, now, zone);

        var includeDebts = summaryEnabled && settings.DebtReminderEnabled
            && CronHelper.HasFiredInWindow(settings.DebtReminderCron, windowStart, now, zone);

        var includeUtilityBills = summaryEnabled && settings.UtilityBillReminderEnabled
            && CronHelper.HasFiredInWindow(settings.UtilityBillReminderCron, windowStart, now, zone);

        var activitySince = summaryEnabled && settings.ExpenseReminderEnabled
            ? CronHelper.GetPeriodStart(settings.ExpenseReminderCron, windowStart, now, zone)
            : null;

        return includeBalance || includeDebts || includeUtilityBills || activitySince is not null
            ? new ReminderDigestRequest(includeBalance, includeDebts, activitySince, includeUtilityBills)
            : null;
    }
}
