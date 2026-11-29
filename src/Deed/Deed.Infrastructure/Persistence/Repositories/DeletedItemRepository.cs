using System.Linq.Expressions;
using Deed.Application.Abstractions.Data;
using Deed.Domain.Entities;
using Deed.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Deed.Infrastructure.Persistence.Repositories;

internal sealed class DeletedItemRepository(IDeedDbContext context) : IDeletedItemRepository
{
    public async Task<DeletedRecords> GetAsync(
        string createdBy,
        DateTimeOffset deletedSince,
        int perKindLimit,
        CancellationToken cancellationToken = default)
    {
        var capitals = await Deleted<Capital>(createdBy, deletedSince).Newest(perKindLimit).ToListAsync(cancellationToken);

        var expenses = await Deleted<Expense>(createdBy, deletedSince)
            .Include(e => e.Capital)
            .Include(e => e.Category)
            .Newest(perKindLimit)
            .ToListAsync(cancellationToken);

        var incomes = await Deleted<Income>(createdBy, deletedSince)
            .Include(i => i.Capital)
            .Include(i => i.Category)
            .Newest(perKindLimit)
            .ToListAsync(cancellationToken);

        var transfers = await Deleted<Transfer>(createdBy, deletedSince)
            .Include(t => t.SourceCapital)
            .Include(t => t.DestinationCapital)
            .Newest(perKindLimit)
            .ToListAsync(cancellationToken);

        var goals = await Deleted<Goal>(createdBy, deletedSince).Newest(perKindLimit).ToListAsync(cancellationToken);

        var debts = await Deleted<Debt>(createdBy, deletedSince).Newest(perKindLimit).ToListAsync(cancellationToken);

        var estimations = await Deleted<BudgetEstimation>(createdBy, deletedSince).Newest(perKindLimit).ToListAsync(cancellationToken);

        var bills = await Deleted<UtilityBill>(createdBy, deletedSince)
            .Include(b => b.Capital)
            .Include(b => b.Category)
            .Newest(perKindLimit)
            .ToListAsync(cancellationToken);

        return new DeletedRecords(capitals, expenses, incomes, transfers, goals, debts, estimations, bills);
    }

    public async Task<TEntity?> GetAsync<TEntity>(
        int id,
        string createdBy,
        CancellationToken cancellationToken = default,
        params Expression<Func<TEntity, object?>>[] includes)
        where TEntity : Entity, IAuditableEntity, ISoftDeletableEntity
    {
        var query = context.Set<TEntity>().IgnoreQueryFilters().AsTracking();

        query = includes.Aggregate(query, (current, include) => current.Include(include));

        return await query.FirstOrDefaultAsync(e => e.Id == id && e.CreatedBy == createdBy, cancellationToken);
    }

    public async Task<CapitalReferences> GetDeletedWithCapitalAsync(
        int capitalId,
        DateTimeOffset deletedAt,
        string createdBy,
        CancellationToken cancellationToken = default)
    {
        var expenses = await context.Set<Expense>().IgnoreQueryFilters().AsTracking()
            .Include(e => e.Category)
            .Where(e => e.CapitalId == capitalId && e.CreatedBy == createdBy && e.IsDeleted && e.DeletedAt == deletedAt)
            .ToListAsync(cancellationToken);

        var incomes = await context.Set<Income>().IgnoreQueryFilters().AsTracking()
            .Include(i => i.Category)
            .Where(i => i.CapitalId == capitalId && i.CreatedBy == createdBy && i.IsDeleted && i.DeletedAt == deletedAt)
            .ToListAsync(cancellationToken);

        var transfers = await context.Set<Transfer>().IgnoreQueryFilters().AsTracking()
            .Include(t => t.SourceCapital)
            .Include(t => t.DestinationCapital)
            .Where(t => (t.SourceCapitalId == capitalId || t.DestinationCapitalId == capitalId)
                && t.CreatedBy == createdBy && t.IsDeleted && t.DeletedAt == deletedAt)
            .ToListAsync(cancellationToken);

        var bills = await context.Set<UtilityBill>().IgnoreQueryFilters().AsTracking()
            .Include(b => b.Category)
            .Where(b => b.CapitalId == capitalId && b.CreatedBy == createdBy && b.IsDeleted && b.DeletedAt == deletedAt)
            .ToListAsync(cancellationToken);

        return new CapitalReferences(expenses, incomes, transfers, bills, [], [], []);
    }

    private IQueryable<TEntity> Deleted<TEntity>(string createdBy, DateTimeOffset deletedSince)
        where TEntity : Entity, IAuditableEntity, ISoftDeletableEntity
        => context.Set<TEntity>()
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(e => e.CreatedBy == createdBy && e.IsDeleted && e.DeletedAt >= deletedSince);
}

internal static class DeletedQueryExtensions
{
    public static IQueryable<TEntity> Newest<TEntity>(this IQueryable<TEntity> query, int limit)
        where TEntity : class, ISoftDeletableEntity
        => query.OrderByDescending(e => e.DeletedAt).Take(limit);
}
