using Deed.Infrastructure.Persistence;

namespace Deed.DataMigrator;

internal interface ITableCopier
{
    string Name { get; }

    Task<long> CopyAsync(
        DeedDbContext source,
        DeedDbContext target,
        int batchSize,
        CancellationToken cancellationToken);

    Task<long> CountAsync(
        DeedDbContext context,
        CancellationToken cancellationToken);

    Task<int> MaxIdAsync(
        DeedDbContext context,
        CancellationToken cancellationToken);

    Task ClearAsync(
        DeedDbContext context,
        CancellationToken cancellationToken);
}
