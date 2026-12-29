using Deed.Domain.Enums;

namespace Deed.Application.BankConnections.Service;

public sealed record BankTransaction(
    string ExternalId,
    BankTransactionDirection Direction,
    decimal Amount,
    string Currency,
    string? Counterparty,
    string? Purpose,
    DateTimeOffset OccurredAt,
    int? Mcc = null,
    decimal? BalanceAfter = null,
    string? Account = null,
    string? CounterpartyAccount = null);
