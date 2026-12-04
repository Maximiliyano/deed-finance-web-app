using Deed.Domain.Enums;

namespace Deed.Application.Reminders;

internal sealed record ReminderDigest(
    DateTimeOffset Now,
    CurrencyType Currency,
    DigestBalance? Balance,
    DigestActivity? Activity,
    DigestBank? Bank,
    DigestDebts? Debts,
    DigestUtilityBills? UtilityBills = null)
{
    public bool HasContent => Balance is not null || Activity is not null || Bank is not null || Debts is not null || UtilityBills is not null;

    public bool OnlyUtilityBills => UtilityBills is not null && Balance is null && Activity is null && Bank is null && Debts is null;
}
