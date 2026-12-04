using Deed.Application.Abstractions.Settings;
using Microsoft.Extensions.Options;
using Quartz;

namespace Deed.Infrastructure.BackgroundJobs.DailyMaintenance;

public sealed class DailyMaintenanceJobSetup(
    IOptions<BackgroundJobsSettings> settings)
    : IConfigureOptions<QuartzOptions>
{
    public void Configure(QuartzOptions options)
    {
        var jobKey = JobKey.Create(nameof(DailyMaintenanceJob));

        options
            .AddJob<DailyMaintenanceJob>(jobBuilder => jobBuilder
            .WithIdentity(jobKey));

        options.AddTrigger(trigger => trigger
            .ForJob(jobKey)
            .WithCronSchedule(settings.Value.CronMaintenanceSchedule));

        options.AddTrigger(trigger => trigger
            .ForJob(jobKey)
            .StartNow());
    }
}
