using Deed.Domain.Entities;
using Deed.Domain.Results;

namespace Deed.Application.BankConnections.Service;

public interface IBankConnectionGateway
{
    IBankStatementProvider? ProviderFor(BankConnection connection);

    Task<bool> LearnCurrencyAsync(
        BankConnection connection,
        IBankStatementProvider provider,
        string secret,
        CancellationToken cancellationToken);

    Task MarkTokenInvalidAsync(
        BankConnection connection,
        CancellationToken cancellationToken);

    Task HandleFailureAsync(
        BankConnection connection,
        IList<Error> errors,
        CancellationToken cancellationToken);
}
