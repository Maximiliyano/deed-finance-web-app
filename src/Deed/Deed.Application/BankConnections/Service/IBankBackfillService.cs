using Deed.Application.BankConnections.Responses;

namespace Deed.Application.BankConnections.Service;

public interface IBankBackfillService
{
    Task<BankHistoryImportResponse> ImportHistoryAsync(
        string createdBy,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken);

    Task<int> BackfillAsync(CancellationToken cancellationToken);

    Task<bool> HasPendingBackfillAsync(CancellationToken cancellationToken);
}
