using Deed.Application.Abstractions.Settings;
using Microsoft.Extensions.Options;
using Quartz;

namespace Deed.Infrastructure.BackgroundJobs.ReminderDigest;

public sealed class ReminderDigestJobSetup(
    IOptions<BackgroundJobsSettings> settings)
    : IConfigureOptions<QuartzOptions>
{
    public void Configure(QuartzOptions options)
        => options.AddCronJob<ReminderDigestJob>(settings.Value.CronReminderCheckSchedule);
}
