
namespace Deed.Application.Reminders;

internal sealed record DigestUtilityBills(
    IReadOnlyList<DigestUtilityBill> Items,
    int ReminderDays);
