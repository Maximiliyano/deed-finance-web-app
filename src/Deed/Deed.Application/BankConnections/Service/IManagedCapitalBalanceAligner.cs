using Deed.Domain.Entities;

namespace Deed.Application.BankConnections.Service;

public interface IManagedCapitalBalanceAligner
{
    Task<bool> AlignAsync(
        BankConnection connection,
        decimal bankBalance,
        CancellationToken cancellationToken);
}
