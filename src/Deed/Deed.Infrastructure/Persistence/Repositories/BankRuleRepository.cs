using Deed.Application.Abstractions.Data;
using Deed.Domain.Entities;
using Deed.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Deed.Infrastructure.Persistence.Repositories;

internal sealed class BankRuleRepository(IDeedDbContext context) : IBankRuleRepository
{
    public async Task<IReadOnlyList<BankRule>> GetByUserAsync(
        string createdBy,
        CancellationToken cancellationToken = default)
        => await context.BankRules
            .Where(r => r.CreatedBy == createdBy)
            .OrderBy(r => r.Id)
            .ToListAsync(cancellationToken);

    public async Task<BankRule?> GetAsync(
        int id,
        string createdBy,
        CancellationToken cancellationToken = default)
        => await context.BankRules
            .FirstOrDefaultAsync(r => r.Id == id && r.CreatedBy == createdBy, cancellationToken);

    public void Create(BankRule rule)
        => context.BankRules.Add(rule);

    public void Delete(BankRule rule)
        => context.BankRules.Remove(rule);
}
