using Deed.Application.Abstractions.Data;
using Deed.Domain.Entities;
using Deed.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Deed.Infrastructure.Persistence.Repositories;

internal sealed class CapitalRepository(IDeedDbContext context)
    : GeneralRepository<Capital>(context), ICapitalRepository
{
    public async Task<IReadOnlyList<CapitalSummary>> GetSummariesAsync(
        ISpecification<Capital> specification,
        CancellationToken cancellationToken = default) =>
        await ApplySpecification(specification)
            .Select(c => new CapitalSummary(
                c,
                c.Incomes.Sum(i => i.Amount),
                c.Expenses.Sum(e => e.Amount),
                c.TransfersIn.Sum(t => t.DestinationAmount),
                c.TransfersOut.Sum(t => t.Amount)))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<CapitalPeriodTotals>> GetPeriodTotalsAsync(
        ISpecification<Capital> specification,
        DateTimeOffset? periodStart,
        DateTimeOffset? periodEnd,
        CancellationToken cancellationToken = default) =>
        await ApplySpecification(specification)
            .Select(c => new CapitalPeriodTotals(
                c.Id,
                c.Incomes
                    .Where(i => (periodStart == null || i.PaymentDate >= periodStart) && (periodEnd == null || i.PaymentDate < periodEnd))
                    .Sum(i => i.Amount),
                c.Expenses
                    .Where(e => (periodStart == null || e.PaymentDate >= periodStart) && (periodEnd == null || e.PaymentDate < periodEnd))
                    .Sum(e => e.Amount),
                c.TransfersIn
                    .Where(t => (periodStart == null || t.CreatedAt >= periodStart) && (periodEnd == null || t.CreatedAt < periodEnd))
                    .Sum(t => t.DestinationAmount),
                c.TransfersOut
                    .Where(t => (periodStart == null || t.CreatedAt >= periodStart) && (periodEnd == null || t.CreatedAt < periodEnd))
                    .Sum(t => t.Amount)))
            .ToListAsync(cancellationToken);

    public async Task<CapitalReferenceCounts> GetReferenceCountsAsync(
        int id,
        CancellationToken cancellationToken = default) =>
        new(
            await DbContext.Expenses.CountAsync(e => e.CapitalId == id, cancellationToken),
            await DbContext.Incomes.CountAsync(i => i.CapitalId == id, cancellationToken),
            await DbContext.Transfers.CountAsync(t => t.SourceCapitalId == id || t.DestinationCapitalId == id, cancellationToken),
            await DbContext.UtilityBills.CountAsync(b => b.CapitalId == id, cancellationToken),
            await DbContext.Debts.CountAsync(d => d.CapitalId == id, cancellationToken),
            await DbContext.BudgetEstimations.CountAsync(e => e.CapitalId == id, cancellationToken),
            await DbContext.BankConnections.CountAsync(c => c.CapitalId == id, cancellationToken));

    public async Task<CapitalReferences> GetReferencesAsync(
        int id,
        CancellationToken cancellationToken = default) =>
        new(
            await DbContext.Expenses.AsTracking().Where(e => e.CapitalId == id).ToListAsync(cancellationToken),
            await DbContext.Incomes.AsTracking().Where(i => i.CapitalId == id).ToListAsync(cancellationToken),
            await DbContext.Transfers.AsTracking()
                .Include(t => t.SourceCapital)
                .Include(t => t.DestinationCapital)
                .Where(t => t.SourceCapitalId == id || t.DestinationCapitalId == id)
                .ToListAsync(cancellationToken),
            await DbContext.UtilityBills.AsTracking().Where(b => b.CapitalId == id).ToListAsync(cancellationToken),
            await DbContext.Debts.AsTracking().Where(d => d.CapitalId == id).ToListAsync(cancellationToken),
            await DbContext.BudgetEstimations.AsTracking().Where(e => e.CapitalId == id).ToListAsync(cancellationToken),
            await DbContext.BankConnections.AsTracking().Where(c => c.CapitalId == id).ToListAsync(cancellationToken));

    public async Task<bool> PatchIncludeInTotalAsync(
        int id,
        bool includeInTotal,
        string createdBy,
        CancellationToken cancellationToken)
    {
        return await DbSet
            .Where(c => c.Id == id && c.CreatedBy == createdBy)
            .ExecuteUpdateAsync(p => p.SetProperty(c => c.IncludeInTotal, includeInTotal), cancellationToken) > 0;
    }

    public async Task<bool> PatchSavingsOnlyAsync(
        int id,
        bool onlyForSavings,
        string createdBy,
        CancellationToken cancellationToken)
    {
        return await DbSet
            .Where(c => c.Id == id && c.CreatedBy == createdBy)
            .ExecuteUpdateAsync(p => p.SetProperty(c => c.OnlyForSavings, onlyForSavings), cancellationToken) > 0;
    }

    public async Task UpdateOrderIndexesAsync(
        IList<(int Id, int OrderIndex)> capitals,
        string createdBy,
        CancellationToken cancellationToken)
    {
        var ids = capitals.Select(c => c.Id).ToArray();
        var entries = await DbSet
            .Where(c => ids.Contains(c.Id) && c.CreatedBy == createdBy)
            .ToListAsync(cancellationToken);

        var orderMap = capitals.ToDictionary(c => c.Id, c => c.OrderIndex);
        foreach (var entity in entries)
        {
            entity.OrderIndex = orderMap[entity.Id];
        }
    }
}
