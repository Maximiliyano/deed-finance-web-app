using Deed.Application.BankConnections.Service;
using Microsoft.Extensions.DependencyInjection;
using Quartz;
using Serilog;

namespace Deed.Infrastructure.BackgroundJobs.BankBackfill;

internal sealed class QuartzBankBackfillTrigger(IServiceProvider serviceProvider) : IBankBackfillTrigger
{
    public async Task TriggerAsync(CancellationToken cancellationToken)
    {
        try
        {
            if (serviceProvider.GetService<ISchedulerFactory>() is not { } factory)
            {
                return;
            }

            var scheduler = await factory.GetScheduler(cancellationToken).ConfigureAwait(false);
            var jobKey = JobKey.Create(nameof(BankBackfillJob));

            if (await IsQueuedOrRunningAsync(scheduler, jobKey, cancellationToken).ConfigureAwait(false))
            {
                return;
            }

            await scheduler.TriggerJob(jobKey, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.Warning(ex, "Could not start the bank history job right away, the next bank sync will start it");
        }
    }

    private static async Task<bool> IsQueuedOrRunningAsync(
        IScheduler scheduler,
        JobKey jobKey,
        CancellationToken cancellationToken)
    {
        var triggers = await scheduler.GetTriggersOfJob(jobKey, cancellationToken).ConfigureAwait(false);

        if (triggers.Count > 0)
        {
            return true;
        }

        var running = await scheduler.GetCurrentlyExecutingJobs(cancellationToken).ConfigureAwait(false);

        return running.Any(job => job.JobDetail.Key.Equals(jobKey));
    }
}
