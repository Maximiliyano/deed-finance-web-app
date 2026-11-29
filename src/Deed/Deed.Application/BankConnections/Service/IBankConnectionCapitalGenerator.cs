using Deed.Domain.Entities;
using Deed.Domain.Results;

namespace Deed.Application.BankConnections.Service;

public interface IBankConnectionCapitalGenerator
{
    Task<Result<int>> GenerateAsync(BankConnection connection, decimal? knownBalance, CancellationToken cancellationToken);
}
