using Deed.Application.Abstractions.Settings;
using Deed.Application.BankConnections.Statements;
using Microsoft.Extensions.Options;
using Quartz;
using Serilog;

namespace Deed.Infrastructure.BackgroundJobs.StatementMailSync;

[DisallowConcurrentExecution]
public sealed class StatementMailSyncJob(
    IOptions<StatementMailSettings> options,
    IStatementMailSyncService syncService) : IJob
{
    internal const string KeysKey = "Keys";

    public async Task Execute(IJobExecutionContext context)
    {
        var settings = options.Value;

        if (!settings.IsEnabled)
        {
            Log.Debug("Job skipped: {Name} is not configured", nameof(StatementMailSyncJob));

            return;
        }

        Log.Information("Job started: {Name}", nameof(StatementMailSyncJob));

        try
        {
            var result = await syncService.PollAsync(ReadKeys(context.MergedJobDataMap), context.CancellationToken).ConfigureAwait(false);

            Log.Information(
                "Statement mailbox {Host} polled: {Seen} unseen, {Processed} processed, {Created} new transaction(s), {Skipped} skipped",
                settings.Host,
                result.Seen,
                result.Processed,
                result.Created,
                result.Skipped);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.Error(ex, "Statement mailbox {Host} could not be polled", settings.Host);
        }

        Log.Information("Job finished: {Name}", nameof(StatementMailSyncJob));
    }

    private static HashSet<string>? ReadKeys(JobDataMap data)
        => data.ContainsKey(KeysKey)
            ? data.GetString(KeysKey)!
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .ToHashSet(StringComparer.OrdinalIgnoreCase)
            : null;
}
