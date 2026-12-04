using Deed.Domain.Enums;

namespace Deed.Application.Reminders;

internal sealed record DigestDebt(
    string Item,
    decimal Amount,
    CurrencyType Currency,
    DateTimeOffset? Deadline);
