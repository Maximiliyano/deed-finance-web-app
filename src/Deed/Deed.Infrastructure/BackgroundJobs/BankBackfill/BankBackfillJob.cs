using Deed.Application.BankConnections.Service;
using Quartz;
using Serilog;
using Serilog.Events;

namespace Deed.Infrastructure.BackgroundJobs.BankBackfill;

[DisallowConcurrentExecution]
public sealed class BankBackfillJob(IBankBackfillService backfillService) : IJob
{
    internal static readonly TimeSpan NextRunDelay = TimeSpan.FromMinutes(1);

    public async Task Execute(IJobExecutionContext context)
    {
        Log.Debug("Job started: {Name}", nameof(BankBackfillJob));

        var imported = await backfillService.BackfillAsync(context.CancellationToken).ConfigureAwait(false);

        Log.Write(
            imported > 0 ? LogEventLevel.Information : LogEventLevel.Debug,
            "Job finished: {Name}, {Imported} transaction(s) imported",
            nameof(BankBackfillJob),
            imported);

        if (await backfillService.HasPendingBackfillAsync(context.CancellationToken).ConfigureAwait(false))
        {
            var next = TriggerBuilder.Create()
                .ForJob(context.JobDetail.Key)
                .StartAt(DateTimeOffset.UtcNow.Add(NextRunDelay))
                .Build();

            await context.Scheduler.ScheduleJob(next, context.CancellationToken).ConfigureAwait(false);
        }
    }
}
