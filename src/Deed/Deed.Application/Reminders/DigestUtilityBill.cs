using Deed.Domain.Enums;

namespace Deed.Application.Reminders;

internal sealed record DigestUtilityBill(
    string Name,
    decimal Amount,
    CurrencyType Currency,
    DateOnly DueDate,
    int DaysLeft);
