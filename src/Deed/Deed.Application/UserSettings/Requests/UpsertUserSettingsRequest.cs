using Deed.Domain.Enums;

namespace Deed.Application.UserSettings.Requests;

public sealed record UpsertUserSettingsRequest(
    string Currency,
    bool BalanceReminderEnabled,
    string? BalanceReminderCron,
    bool ExpenseReminderEnabled,
    string? ExpenseReminderCron,
    bool DebtReminderEnabled,
    string? DebtReminderCron,
    bool EmailNotificationsEnabled,
    bool BankAlertsEmailEnabled = false,
    string Theme = nameof(ThemeType.System),
    bool UtilityBillReminderEnabled = false,
    string? UtilityBillReminderCron = null,
    string? TimeZoneId = null,
    bool AiCategorySuggestionsEnabled = false);
