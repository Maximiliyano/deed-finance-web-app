using Deed.Domain.Entities;
using Deed.Domain.Results;

namespace Deed.Application.BankConnections.Service;

public interface IBankConnectionConnector
{
    Task<Result> ConnectAsync(
        BankConnectionDraft draft,
        CancellationToken cancellationToken);

    Task<Result> CompleteAsync(
        BankConnection connection,
        bool generateCapital,
        decimal? balance,
        CancellationToken cancellationToken);
}
