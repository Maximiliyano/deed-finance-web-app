using System.Linq.Expressions;
using Deed.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Deed.DataMigrator;

internal sealed class SumCheck<T>(
    string name,
    Expression<Func<T, decimal>> selector) : ISumCheck
    where T : class
{
    public string Name { get; } = name;

    public Task<decimal> SumAsync(
        DeedDbContext context,
        CancellationToken cancellationToken)
        => ((DbContext)context).Set<T>().IgnoreQueryFilters().SumAsync(selector, cancellationToken);
}
