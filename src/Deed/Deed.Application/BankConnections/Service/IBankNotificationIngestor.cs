using Deed.Domain.Entities;

namespace Deed.Application.BankConnections.Service;

public interface IBankNotificationIngestor
{
    Task<int> IngestAsync(
        BankConnection connection,
        IReadOnlyCollection<BankTransaction> transactions,
        bool markSynced,
        CancellationToken cancellationToken);

    Task<int> IngestStatementAsync(
        BankConnection connection,
        IReadOnlyCollection<BankTransaction> transactions,
        CancellationToken cancellationToken);

    Task<int> StageHistoryAsync(
        string createdBy,
        string label,
        int? connectionId,
        string? currency,
        IReadOnlyCollection<BankTransaction> transactions,
        CancellationToken cancellationToken);

    Task AddHistoryToCapitalAsync(
        BankConnection connection,
        DateTimeOffset from,
        CancellationToken cancellationToken);
}
