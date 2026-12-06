using Deed.Infrastructure.Persistence;

namespace Deed.DataMigrator;

internal interface ISumCheck
{
    string Name { get; }

    Task<decimal> SumAsync(
        DeedDbContext context,
        CancellationToken cancellationToken);
}
