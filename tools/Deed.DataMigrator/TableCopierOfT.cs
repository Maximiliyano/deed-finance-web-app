using System.Linq.Expressions;
using Deed.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Deed.DataMigrator;

internal sealed class TableCopier<T>(Expression<Func<T, int?>> idSelector) : ITableCopier
    where T : class
{
    public string Name { get; } = typeof(T).Name;

    public async Task<long> CopyAsync(
        DeedDbContext source,
        DeedDbContext target,
        int batchSize,
        CancellationToken cancellationToken)
    {
        long copied = 0;
        var batch = new List<T>(batchSize);

        await foreach (var row in Rows(source).AsNoTracking().AsAsyncEnumerable().WithCancellation(cancellationToken))
        {
            batch.Add(row);

            if (batch.Count >= batchSize)
            {
                copied += await FlushAsync(target, batch, cancellationToken);
            }
        }

        if (batch.Count > 0)
        {
            copied += await FlushAsync(target, batch, cancellationToken);
        }

        return copied;
    }

    public Task<long> CountAsync(
        DeedDbContext context,
        CancellationToken cancellationToken)
        => Rows(context).LongCountAsync(cancellationToken);

    public async Task<int> MaxIdAsync(
        DeedDbContext context,
        CancellationToken cancellationToken)
        => await Rows(context).MaxAsync(idSelector, cancellationToken) ?? 0;

    public Task ClearAsync(
        DeedDbContext context,
        CancellationToken cancellationToken)
        => Rows(context).ExecuteDeleteAsync(cancellationToken);

    private static IQueryable<T> Rows(DeedDbContext context)
        => ((DbContext)context).Set<T>().IgnoreQueryFilters();

    private static async Task<int> FlushAsync(
        DeedDbContext target,
        List<T> batch,
        CancellationToken cancellationToken)
    {
        var count = batch.Count;

        target.AddRange(batch);
        await target.SaveChangesAsync(cancellationToken);
        target.ChangeTracker.Clear();
        batch.Clear();

        return count;
    }
}
