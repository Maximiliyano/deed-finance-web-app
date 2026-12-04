using Deed.Domain.Enums;

namespace Deed.Application.Reminders;

internal sealed record DigestBankItem(
    DateTimeOffset OccurredAt,
    BankTransactionType Type,
    BankTransactionDirection Direction,
    decimal Amount,
    string Currency,
    string? Counterparty,
    string? AccountLabel,
    string? Purpose = null,
    decimal? BalanceAfter = null);
