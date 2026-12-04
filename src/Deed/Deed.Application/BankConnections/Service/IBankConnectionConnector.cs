using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Results;

namespace Deed.Application.BankConnections.Service;

public sealed record BankConnectionDraft(
    BankProvider Provider,
    string Token,
    string Iban,
    string? ProviderAccountId,
    string DefaultLabel,
    string? Label,
    string? Currency,
    IReadOnlyCollection<BankTransaction> History,
    DateTimeOffset HistoryStart,
    bool GenerateCapital,
    decimal? Balance);

public interface IBankConnectionConnector
{
    Task<Result> ConnectAsync(BankConnectionDraft draft, CancellationToken cancellationToken);

    Task<Result> CompleteAsync(BankConnection connection, bool generateCapital, decimal? balance, CancellationToken cancellationToken);
}
