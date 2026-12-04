namespace Deed.Application.UserSettings.Responses;

public sealed record UserSettingsResponse(
    string Currency,
    string Theme,
    bool BalanceReminderEnabled,
    string? BalanceReminderCron,
    bool ExpenseReminderEnabled,
    string? ExpenseReminderCron,
    bool DebtReminderEnabled,
    string? DebtReminderCron,
    bool EmailNotificationsEnabled,
    bool BankAlertsEmailEnabled,
    bool UtilityBillReminderEnabled,
    string? UtilityBillReminderCron,
    string? TimeZoneId,
    bool AiCategorySuggestionsEnabled);
