using Deed.Domain.Enums;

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
