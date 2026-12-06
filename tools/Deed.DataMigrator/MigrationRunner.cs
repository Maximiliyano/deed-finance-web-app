using Deed.Infrastructure.Persistence;
using Deed.Infrastructure.Persistence.Constants;
using Microsoft.EntityFrameworkCore;

namespace Deed.DataMigrator;

internal static class MigrationRunner
{
    private const int Success = 0;

    private const int VerificationFailed = 1;

    private const int TargetNotEmpty = 2;

    public static async Task<int> RunAsync(
        MigratorOptions options,
        CancellationToken cancellationToken)
    {
        await using var source = DeedDbContextFactory.Create(DatabaseProvider.SqlServer, options.Source);
        await using var target = DeedDbContextFactory.Create(DatabaseProvider.PostgreSql, options.Target);

        if (options.DryRun)
        {
            return await DryRunAsync(source, target, cancellationToken);
        }

        if (!options.SkipMigrate)
        {
            Console.WriteLine("Applying PostgreSQL migrations to the target...");
            await target.Database.MigrateAsync(cancellationToken);
        }

        var blockers = await NonEmptyTablesAsync(target, cancellationToken);

        if (blockers.Count > 0 && !options.TruncateTarget)
        {
            Console.Error.WriteLine("The target already contains data. Re-run with --truncate-target to replace it:");

            foreach (var blocker in blockers)
            {
                Console.Error.WriteLine($"  {blocker}");
            }

            return TargetNotEmpty;
        }

        await ClearTargetAsync(target, options.TruncateTarget, cancellationToken);

        foreach (var table in CopyPlan.Tables)
        {
            var copied = await table.CopyAsync(source, target, options.BatchSize, cancellationToken);

            Console.WriteLine($"Copied {copied,8} rows into {table.Name}");
        }

        await SequenceResetter.ResetAsync(target, cancellationToken);
        Console.WriteLine("Identity sequences reset.");

        return await MigrationVerifier.VerifyAsync(source, target, cancellationToken)
            ? Success
            : VerificationFailed;
    }

    private static async Task<int> DryRunAsync(
        DeedDbContext source,
        DeedDbContext target,
        CancellationToken cancellationToken)
    {
        Console.WriteLine("Dry run: nothing is written.");
        Console.WriteLine();

        foreach (var table in CopyPlan.Tables)
        {
            var count = await table.CountAsync(source, cancellationToken);

            Console.WriteLine($"{table.Name,-26}{count,10} rows in the source");
        }

        var pending = (await target.Database.GetPendingMigrationsAsync(cancellationToken)).Count();

        Console.WriteLine();
        Console.WriteLine($"Target has {pending} pending PostgreSQL migration(s).");

        if (pending == 0)
        {
            var blockers = await NonEmptyTablesAsync(target, cancellationToken);

            Console.WriteLine(blockers.Count == 0
                ? "Target is empty."
                : $"Target contains data ({string.Join(", ", blockers)}); --truncate-target is required.");
        }

        return Success;
    }

    private static async Task<List<string>> NonEmptyTablesAsync(
        DeedDbContext target,
        CancellationToken cancellationToken)
    {
        var result = new List<string>();

        foreach (var table in CopyPlan.Tables.Where(t => t.Name != nameof(Domain.Entities.Category)))
        {
            var count = await table.CountAsync(target, cancellationToken);

            if (count > 0)
            {
                result.Add($"{table.Name}: {count} rows");
            }
        }

        return result;
    }

    private static async Task ClearTargetAsync(
        DeedDbContext target,
        bool everything,
        CancellationToken cancellationToken)
    {
        if (!everything)
        {
            await CopyPlan.Tables[0].ClearAsync(target, cancellationToken);

            return;
        }

        foreach (var table in CopyPlan.Tables.Reverse())
        {
            await table.ClearAsync(target, cancellationToken);
        }
    }
}
