using Deed.Application.DeletedItems;
using Quartz;
using Serilog;

namespace Deed.Infrastructure.BackgroundJobs.SoftDeletePurge;

[DisallowConcurrentExecution]
public sealed class SoftDeletePurgeJob(ISoftDeletePurgeService purgeService) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        Log.Information("Job started: {Name}", nameof(SoftDeletePurgeJob));

        var purged = await purgeService.PurgeAsync(context.CancellationToken).ConfigureAwait(false);

        Log.Information("Job finished: {Name}, records purged: {Count}", nameof(SoftDeletePurgeJob), purged);
    }
}
