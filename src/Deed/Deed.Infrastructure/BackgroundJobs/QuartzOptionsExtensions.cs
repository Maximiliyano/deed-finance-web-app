using Quartz;

namespace Deed.Infrastructure.BackgroundJobs;

internal static class QuartzOptionsExtensions
{
    internal static void AddCronJob<TJob>(
        this QuartzOptions options,
        string cronExpression,
        bool runAtStartup = false)
        where TJob : IJob
    {
        var jobKey = JobKey.Create(typeof(TJob).Name);

        options.AddJob<TJob>(jobBuilder => jobBuilder.WithIdentity(jobKey));

        options.AddTrigger(trigger => trigger
            .ForJob(jobKey)
            .WithCronSchedule(cronExpression));

        if (runAtStartup)
        {
            options.AddTrigger(trigger => trigger
                .ForJob(jobKey)
                .StartNow());
        }
    }
}
