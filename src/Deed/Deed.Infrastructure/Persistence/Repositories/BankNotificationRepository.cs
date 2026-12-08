using Deed.Application.Abstractions.Data;
using Deed.Domain.Constants;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Deed.Infrastructure.Persistence.Repositories;

internal sealed class BankNotificationRepository(IDeedDbContext context)
    : GeneralRepository<BankNotification>(context), IBankNotificationRepository
{
    private const int MaxCounterparties = 500;

    public async Task<IReadOnlyList<BankTransactionPoint>> GetPointsAsync(
        ISpecification<BankNotification> specification,
        CancellationToken cancellationToken = default) =>
        await ApplySpecification(specification)
            .Select(n => new BankTransactionPoint(
                n.BankConnectionId,
                n.Currency,
                n.Direction,
                n.Type,
                n.OccurredAt,
                n.Amount))
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<string>> GetExternalIdsAsync(
        ISpecification<BankNotification> specification,
        CancellationToken cancellationToken = default) =>
        await ApplySpecification(specification)
            .Select(n => n.ExternalId)
            .ToListAsync(cancellationToken);

    public async Task<int> SetCurrencyAsync(
        string createdBy,
        int connectionId,
        string currency,
        CancellationToken cancellationToken = default) =>
        await DbSet
            .Where(n => n.CreatedBy == createdBy && n.BankConnectionId == connectionId && n.Currency != currency)
            .ExecuteUpdateAsync(p => p.SetProperty(n => n.Currency, currency), cancellationToken);

    public async Task<int> ReassignAsync(
        string createdBy,
        IReadOnlyCollection<string> externalIds,
        int connectionId,
        string? accountLabel,
        CancellationToken cancellationToken = default) =>
        await DbSet
            .Where(n => n.CreatedBy == createdBy
                && externalIds.Contains(n.ExternalId)
                && n.BankConnectionId != connectionId
                && n.ImportStatus != BankImportStatus.Imported)
            .ExecuteUpdateAsync(
                p => p.SetProperty(n => n.BankConnectionId, connectionId).SetProperty(n => n.AccountLabel, accountLabel),
                cancellationToken);

    public async Task<int> MarkReadAsync(
        string createdBy,
        IReadOnlyCollection<int>? ids,
        CancellationToken cancellationToken = default)
    {
        var selected = ids?.ToList();

        return await DbSet
            .Where(n => n.CreatedBy == createdBy && !n.IsRead && (selected == null || selected.Contains(n.Id)))
            .ExecuteUpdateAsync(p => p.SetProperty(n => n.IsRead, true), cancellationToken);
    }

    public async Task<int> DeleteByConnectionsAsync(
        string createdBy,
        IReadOnlyCollection<int> connectionIds,
        CancellationToken cancellationToken = default)
    {
        var ids = connectionIds.ToList();

        return await DbSet
            .Where(n => n.CreatedBy == createdBy && n.BankConnectionId != null && ids.Contains(n.BankConnectionId.Value))
            .ExecuteDeleteAsync(cancellationToken);
    }

    public async Task<DateTimeOffset?> GetOldestAsync(
        ISpecification<BankNotification> specification,
        CancellationToken cancellationToken = default) =>
        await ApplySpecification(specification)
            .MinAsync(n => (DateTimeOffset?)n.OccurredAt, cancellationToken);

    public async Task<IReadOnlyList<BankCounterpartyTotal>> GetCounterpartyTotalsAsync(
        ISpecification<BankNotification> specification,
        CancellationToken cancellationToken = default) =>
        await ApplySpecification(specification)
            .GroupBy(n => new { n.Currency, n.Direction, n.Counterparty })
            .OrderByDescending(g => g.Sum(n => n.Amount))
            .Take(MaxCounterparties)
            .Select(g => new BankCounterpartyTotal(
                g.Key.Currency,
                g.Key.Direction,
                g.Key.Counterparty,
                g.Sum(n => n.Amount),
                g.Count()))
            .ToListAsync(cancellationToken);
}
