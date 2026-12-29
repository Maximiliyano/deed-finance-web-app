namespace Deed.Application.Reminders;

public sealed record ReminderDigestRequest(
    bool IncludeBalance,
    bool IncludeDebts,
    DateTimeOffset? ActivitySince,
    bool IncludeUtilityBills = false);
