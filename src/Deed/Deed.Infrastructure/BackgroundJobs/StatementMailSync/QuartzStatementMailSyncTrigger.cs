using Deed.Application.BankConnections.Service;
using Microsoft.Extensions.DependencyInjection;
using Quartz;
using Serilog;

namespace Deed.Infrastructure.BackgroundJobs.StatementMailSync;

internal sealed class QuartzStatementMailSyncTrigger(IServiceProvider serviceProvider) : IStatementMailSyncTrigger
{
    public async Task TriggerAsync(IReadOnlyCollection<string> keys, CancellationToken cancellationToken)
    {
        try
        {
            if (keys.Count == 0 || serviceProvider.GetService<ISchedulerFactory>() is not { } factory)
            {
                return;
            }

            var scheduler = await factory.GetScheduler(cancellationToken).ConfigureAwait(false);

            var data = new JobDataMap { [StatementMailSyncJob.KeysKey] = string.Join(',', keys) };

            await scheduler.TriggerJob(JobKey.Create(nameof(StatementMailSyncJob)), data, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.Warning(ex, "Could not start the statement mailbox check right away, it will run on its schedule");
        }
    }
}
