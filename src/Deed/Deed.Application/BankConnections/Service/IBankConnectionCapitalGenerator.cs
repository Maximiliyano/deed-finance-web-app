using Deed.Application.BankConnections.Responses;
using Deed.Domain.Entities;
using Deed.Domain.Results;

namespace Deed.Application.BankConnections.Service;

public interface IBankConnectionCapitalGenerator
{
    Task<Result<BankCapitalGenerationResponse>> GenerateAsync(
        BankConnection connection,
        decimal? knownBalance,
        CancellationToken cancellationToken);
}
