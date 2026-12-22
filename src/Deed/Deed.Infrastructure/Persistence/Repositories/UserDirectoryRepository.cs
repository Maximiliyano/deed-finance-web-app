using Deed.Application.Abstractions.Data;
using Deed.Domain.Constants;
using Deed.Domain.Entities;
using Deed.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Deed.Infrastructure.Persistence.Repositories;

internal sealed class UserDirectoryRepository(IDeedDbContext context) : IUserDirectoryRepository
{
    private const int CapitalsKind = 0;
    private const int ExpensesKind = 1;
    private const int IncomesKind = 2;
    private const int TransfersKind = 3;
    private const int GoalsKind = 4;
    private const int DebtsKind = 5;
    private const int UtilityBillsKind = 6;
    private const int BankConnectionsKind = 7;

    public async Task<UserDirectoryPage> GetPageAsync(
        string? search,
        string excludeUserId,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        var term = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

        var ids = context.Capitals
            .Select(c => c.CreatedBy)
            .Union(context.UserSettings.Select(s => s.CreatedBy))
            .Where(id => id != SystemUser.Name && id != excludeUserId);

        if (term is not null)
        {
            var upperTerm = term.ToUpperInvariant();

#pragma warning disable CA1304, CA1311, CA1862
            ids = ids.Where(id => id.ToUpper().Contains(upperTerm)
                || context.UserSettings.Any(s => s.CreatedBy == id && s.Email != null && s.Email.ToUpper().Contains(upperTerm)));
#pragma warning restore CA1304, CA1311, CA1862
        }

        var total = await ids.CountAsync(cancellationToken);

        var rows = await ids
            .Select(id => new
            {
                UserId = id,
                Email = context.UserSettings.Where(s => s.CreatedBy == id).Select(s => s.Email).FirstOrDefault()
            })
            .OrderBy(u => u.Email ?? u.UserId)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);

        return new UserDirectoryPage(total, [.. rows.Select(r => new UserDirectoryEntry(r.UserId, r.Email))]);
    }

    public async Task<IReadOnlyList<UserDirectoryEntry>> SearchByEmailAsync(
        string term,
        string excludeUserId,
        int take,
        CancellationToken cancellationToken = default)
    {
        var upperTerm = term.ToUpperInvariant();

#pragma warning disable CA1304, CA1311, CA1862
        var rows = await context.UserSettings
            .Where(s => s.CreatedBy != SystemUser.Name
                && s.CreatedBy != excludeUserId
                && s.Email != null
                && s.Email.ToUpper().Contains(upperTerm))
#pragma warning restore CA1304, CA1311, CA1862
            .OrderBy(s => s.Email)
            .Take(take)
            .Select(s => new { UserId = s.CreatedBy, s.Email })
            .ToListAsync(cancellationToken);

        return [.. rows.Select(r => new UserDirectoryEntry(r.UserId, r.Email))];
    }

    public async Task<bool> ExistsAsync(
        string userId,
        CancellationToken cancellationToken = default)
        => userId != SystemUser.Name
            && (await context.Capitals.AnyAsync(c => c.CreatedBy == userId, cancellationToken)
                || await context.UserSettings.AnyAsync(s => s.CreatedBy == userId, cancellationToken));

    public async Task<IReadOnlyDictionary<string, UserDataCounts>> GetDataCountsAsync(
        IReadOnlyCollection<string> userIds,
        CancellationToken cancellationToken = default)
    {
        if (userIds.Count == 0)
        {
            return new Dictionary<string, UserDataCounts>();
        }

        var ids = userIds.ToArray();

        var rows = await OwnedBy(context.Capitals, ids, CapitalsKind)
            .Concat(OwnedBy(context.Expenses, ids, ExpensesKind))
            .Concat(OwnedBy(context.Incomes, ids, IncomesKind))
            .Concat(OwnedBy(context.Transfers, ids, TransfersKind))
            .Concat(OwnedBy(context.Goals, ids, GoalsKind))
            .Concat(OwnedBy(context.Debts, ids, DebtsKind))
            .Concat(OwnedBy(context.UtilityBills, ids, UtilityBillsKind))
            .Concat(OwnedBy(context.BankConnections, ids, BankConnectionsKind))
            .GroupBy(r => new { r.UserId, r.Kind })
            .Select(g => new { g.Key.UserId, g.Key.Kind, Count = g.Count() })
            .ToListAsync(cancellationToken);

        return rows
            .GroupBy(r => r.UserId)
            .ToDictionary(
                g => g.Key,
                g =>
                {
                    int Count(int kind) => g.FirstOrDefault(r => r.Kind == kind)?.Count ?? 0;

                    return new UserDataCounts(
                        Count(CapitalsKind),
                        Count(ExpensesKind),
                        Count(IncomesKind),
                        Count(TransfersKind),
                        Count(GoalsKind),
                        Count(DebtsKind),
                        Count(UtilityBillsKind),
                        Count(BankConnectionsKind));
                });
    }

    private static IQueryable<CountRow> OwnedBy<TEntity>(
        DbSet<TEntity> set,
        string[] userIds,
        int kind)
        where TEntity : Entity, IAuditableEntity
        => set
            .Where(e => userIds.Contains(e.CreatedBy))
            .Select(e => new CountRow { UserId = e.CreatedBy, Kind = kind });
}
