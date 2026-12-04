using Deed.Domain.Enums;

namespace Deed.Application.Reminders;

internal sealed record DigestCapital(
    string Name,
    decimal Balance,
    CurrencyType Currency);
