using Deed.Application.Abstractions.Data;
using Deed.Domain.Entities;
using Deed.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Deed.Infrastructure.Persistence.Repositories;

internal sealed class BankContactRepository(IDeedDbContext context) : IBankContactRepository
{
    public async Task<IReadOnlyList<BankContact>> GetByUserAsync(
        string createdBy,
        CancellationToken cancellationToken = default)
        => await context.BankContacts
            .Include(c => c.Identifiers)
            .Where(c => c.CreatedBy == createdBy)
            .OrderBy(c => c.Id)
            .ToListAsync(cancellationToken);

    public async Task<BankContact?> GetAsync(
        int id,
        string createdBy,
        CancellationToken cancellationToken = default)
        => await context.BankContacts
            .Include(c => c.Identifiers)
            .FirstOrDefaultAsync(c => c.Id == id && c.CreatedBy == createdBy, cancellationToken);

    public void Create(BankContact contact)
        => context.BankContacts.Add(contact);

    public void Delete(BankContact contact)
        => context.BankContacts.Remove(contact);
}
