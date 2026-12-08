using Deed.Domain.Enums;

namespace Deed.Domain.Repositories;

public sealed record BankTransactionPoint(
    int? BankConnectionId,
    string? Currency,
    BankTransactionDirection Direction,
    BankTransactionType Type,
    DateTimeOffset OccurredAt,
    decimal Amount);
