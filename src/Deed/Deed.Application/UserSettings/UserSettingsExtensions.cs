using Deed.Application.UserSettings.Commands.Upsert;
using Deed.Application.UserSettings.Responses;
using Deed.Domain.Enums;
using DomainUserSettings = Deed.Domain.Entities.UserSettings;

namespace Deed.Application.UserSettings;

internal static class UserSettingsExtensions
{
    internal static UserSettingsResponse ToResponse(this DomainUserSettings settings)
        => new(
            settings.Currency.ToString(),
            settings.Theme.ToString(),
            settings.BalanceReminderEnabled,
            settings.BalanceReminderCron,
            settings.ExpenseReminderEnabled,
            settings.ExpenseReminderCron,
            settings.DebtReminderEnabled,
            settings.DebtReminderCron,
            settings.EmailNotificationsEnabled,
            settings.BankAlertsEmailEnabled,
            settings.UtilityBillReminderEnabled,
            settings.UtilityBillReminderCron,
            settings.TimeZoneId,
            settings.AiCategorySuggestionsEnabled);

    internal static string? NormalizeTimeZone(string? timeZoneId)
        => string.IsNullOrWhiteSpace(timeZoneId) ? null : timeZoneId.Trim();

    internal static string? NormalizeCron(string? cron)
        => string.IsNullOrWhiteSpace(cron) ? null : cron.Trim();

    internal static DomainUserSettings ToEntity(this UpsertUserSettingsCommand command)
        => new()
        {
            Currency = Enum.Parse<CurrencyType>(command.Currency),
            Theme = Enum.Parse<ThemeType>(command.Theme),
            BalanceReminderEnabled = command.BalanceReminderEnabled,
            BalanceReminderCron = command.BalanceReminderCron,
            ExpenseReminderEnabled = command.ExpenseReminderEnabled,
            ExpenseReminderCron = command.ExpenseReminderCron,
            DebtReminderEnabled = command.DebtReminderEnabled,
            DebtReminderCron = command.DebtReminderCron,
            EmailNotificationsEnabled = command.EmailNotificationsEnabled,
            BankAlertsEmailEnabled = command.BankAlertsEmailEnabled,
            UtilityBillReminderEnabled = command.UtilityBillReminderEnabled,
            UtilityBillReminderCron = NormalizeCron(command.UtilityBillReminderCron),
            TimeZoneId = NormalizeTimeZone(command.TimeZoneId),
            AiCategorySuggestionsEnabled = command.AiCategorySuggestionsEnabled,
        };
}
