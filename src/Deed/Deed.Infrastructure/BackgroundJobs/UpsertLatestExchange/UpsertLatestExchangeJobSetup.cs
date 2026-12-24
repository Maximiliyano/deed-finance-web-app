using Deed.Application.Abstractions.Settings;
using Microsoft.Extensions.Options;
using Quartz;

namespace Deed.Infrastructure.BackgroundJobs.UpsertLatestExchange;

public sealed class UpsertLatestExchangeJobSetup(
    IOptions<BackgroundJobsSettings> settings)
    : IConfigureOptions<QuartzOptions>
{
    public void Configure(QuartzOptions options)
        => options.AddCronJob<UpsertLatestExchangeJob>(settings.Value.CronExchangeSchedule, runAtStartup: true);
}
