using Deed.Application.Abstractions.Data;
using Deed.Domain.Entities;
using Deed.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Deed.Infrastructure.Persistence.Repositories;

internal sealed class IncomeRepository(IDeedDbContext context)
    : GeneralRepository<Income>(context), IIncomeRepository
{
    public async Task<IReadOnlySet<string>> GetBankExternalIdsAsync(
        int capitalId,
        CancellationToken cancellationToken = default) =>
        (await DbSet
            .IgnoreQueryFilters()
            .Where(i => i.CapitalId == capitalId && i.BankExternalId != null)
            .Select(i => i.BankExternalId!)
            .ToListAsync(cancellationToken))
        .ToHashSet(StringComparer.Ordinal);

    public async Task<IReadOnlyDictionary<string, int>> GetLiveBankRecordCategoriesAsync(
        string createdBy,
        CancellationToken cancellationToken = default) =>
        (await DbSet
            .AsNoTracking()
            .Where(i => i.CreatedBy == createdBy && i.BankExternalId != null)
            .Select(i => new { Id = i.BankExternalId!, i.CategoryId })
            .ToListAsync(cancellationToken))
        .GroupBy(r => r.Id, StringComparer.Ordinal)
        .ToDictionary(g => g.Key, g => g.First().CategoryId, StringComparer.Ordinal);

    public async Task<IReadOnlyList<CategoryAmount>> GetTotalsByCategoryAsync(
        string createdBy,
        IReadOnlyCollection<int>? capitalIds,
        DateTimeOffset? periodStart,
        DateTimeOffset? periodEnd,
        CancellationToken cancellationToken = default) =>
        await DbSet
            .AsNoTracking()
            .Where(i => i.CreatedBy == createdBy
                && (capitalIds == null || capitalIds.Contains(i.CapitalId))
                && (periodStart == null || i.PaymentDate >= periodStart)
                && (periodEnd == null || i.PaymentDate < periodEnd))
            .GroupBy(i => new { i.CategoryId, i.Category!.Name, i.Capital!.Currency })
            .Select(g => new CategoryAmount(g.Key.CategoryId, g.Key.Name, g.Key.Currency, g.Sum(i => i.Amount)))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<CategoryPoint>> GetCategoryPointsAsync(
        string createdBy,
        IReadOnlyCollection<int>? capitalIds,
        DateTimeOffset periodStart,
        DateTimeOffset periodEnd,
        CancellationToken cancellationToken = default) =>
        await DbSet
            .AsNoTracking()
            .Where(i => i.CreatedBy == createdBy
                && (capitalIds == null || capitalIds.Contains(i.CapitalId))
                && i.PaymentDate >= periodStart
                && i.PaymentDate < periodEnd)
            .Select(i => new CategoryPoint(i.CategoryId, i.Category!.Name, i.Capital!.Currency, i.PaymentDate, i.Amount))
            .ToListAsync(cancellationToken);
}
