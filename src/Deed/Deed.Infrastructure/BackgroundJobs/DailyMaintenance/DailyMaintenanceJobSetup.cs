using Deed.Application.Abstractions.Settings;
using Microsoft.Extensions.Options;
using Quartz;

namespace Deed.Infrastructure.BackgroundJobs.DailyMaintenance;

public sealed class DailyMaintenanceJobSetup(
    IOptions<BackgroundJobsSettings> settings)
    : IConfigureOptions<QuartzOptions>
{
    public void Configure(QuartzOptions options)
        => options.AddCronJob<DailyMaintenanceJob>(settings.Value.CronMaintenanceSchedule, runAtStartup: true);
}
