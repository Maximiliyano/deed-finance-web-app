using Deed.Domain.Enums;

namespace Deed.Domain.Repositories;

public sealed record BankTransactionTotal(
    int? BankConnectionId,
    string? Currency,
    BankTransactionDirection Direction,
    BankTransactionType Type,
    DateOnly Start,
    decimal Amount,
    int Count);
