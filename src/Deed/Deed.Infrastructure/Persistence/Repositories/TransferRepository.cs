using Deed.Application.Abstractions.Data;
using Deed.Domain.Entities;
using Deed.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Deed.Infrastructure.Persistence.Repositories;

internal sealed class TransferRepository(IDeedDbContext context)
    : GeneralRepository<Transfer>(context), ITransferRepository
{
    public async Task<IReadOnlySet<string>> GetBankExternalIdsAsync(
        int capitalId,
        CancellationToken cancellationToken = default) =>
        (await DbContext.Transfers
            .IgnoreQueryFilters()
            .Where(t => (t.SourceCapitalId == capitalId || t.DestinationCapitalId == capitalId) && t.BankExternalId != null)
            .Select(t => t.BankExternalId!)
            .ToListAsync(cancellationToken))
        .ToHashSet(StringComparer.Ordinal);
}
