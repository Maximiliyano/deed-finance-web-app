using Deed.Domain.Enums;

namespace Deed.Application.Reminders;

internal sealed record DigestBankTotal(
    BankTransactionType Type,
    BankTransactionDirection Direction,
    string Currency,
    int Count,
    decimal Amount);
