using Deed.Application.BankConnections.Service;
using Deed.Application.BudgetEstimations.Recurring;
using Deed.Application.DeletedItems;
using Quartz;
using Serilog;

namespace Deed.Infrastructure.BackgroundJobs.DailyMaintenance;

[DisallowConcurrentExecution]
public sealed class DailyMaintenanceJob(
    ISoftDeletePurgeService purgeService,
    IBankAccountRefreshService accountRefreshService,
    IRecurringBudgetEstimationService estimationService)
    : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        Log.Information("Job started: {Name}", nameof(DailyMaintenanceJob));

        await RunAsync("soft-delete purge", purgeService.PurgeAsync, context.CancellationToken).ConfigureAwait(false);
        await RunAsync("bank account refresh", accountRefreshService.RefreshAsync, context.CancellationToken).ConfigureAwait(false);
        await RunAsync("recurring estimations", estimationService.CreateDueAsync, context.CancellationToken).ConfigureAwait(false);

        Log.Information("Job finished: {Name}", nameof(DailyMaintenanceJob));
    }

    private static async Task RunAsync(
        string step,
        Func<CancellationToken, Task<int>> action,
        CancellationToken cancellationToken)
    {
        try
        {
            var count = await action(cancellationToken).ConfigureAwait(false);

            Log.Information("Maintenance step {Step} finished, {Count} record(s) affected", step, count);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.Error(ex, "Maintenance step {Step} failed", step);
        }
    }
}
