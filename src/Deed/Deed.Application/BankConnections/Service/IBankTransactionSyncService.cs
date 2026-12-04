using Deed.Domain.Entities;

namespace Deed.Application.BankConnections.Service;

public interface IBankTransactionSyncService
{
    Task<int> SyncAsync(CancellationToken cancellationToken);

    Task<int> SyncUserAsync(
        string createdBy,
        CancellationToken cancellationToken);

    Task<int> ImportLiveAsync(
        BankConnection connection,
        IReadOnlyCollection<BankTransaction> transactions,
        CancellationToken cancellationToken);

    Task<int> ImportStatementAsync(
        BankConnection connection,
        IReadOnlyCollection<BankTransaction> transactions,
        CancellationToken cancellationToken);
}
