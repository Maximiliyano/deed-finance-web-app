using Deed.Application.UserSettings.Commands.Upsert;
using Deed.Application.UserSettings.Responses;
using Deed.Domain.Enums;
using DomainUserSettings = Deed.Domain.Entities.UserSettings;

namespace Deed.Application.UserSettings;

internal static class UserSettingsExtensions
{
    internal const CurrencyType DefaultCurrency = CurrencyType.UAH;

    internal static CurrencyType ResolveCurrency(this DomainUserSettings? settings)
        => settings is null || settings.Currency == CurrencyType.None ? DefaultCurrency : settings.Currency;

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
    {
        var settings = new DomainUserSettings();
        settings.ApplyUpdate(command);

        return settings;
    }

    internal static void ApplyUpdate(
        this DomainUserSettings settings,
        UpsertUserSettingsCommand command)
    {
        settings.Currency = Enum.Parse<CurrencyType>(command.Currency);
        settings.Theme = Enum.Parse<ThemeType>(command.Theme);
        settings.BalanceReminderEnabled = command.BalanceReminderEnabled;
        settings.BalanceReminderCron = command.BalanceReminderCron;
        settings.ExpenseReminderEnabled = command.ExpenseReminderEnabled;
        settings.ExpenseReminderCron = command.ExpenseReminderCron;
        settings.DebtReminderEnabled = command.DebtReminderEnabled;
        settings.DebtReminderCron = command.DebtReminderCron;
        settings.EmailNotificationsEnabled = command.EmailNotificationsEnabled;
        settings.BankAlertsEmailEnabled = command.BankAlertsEmailEnabled;
        settings.UtilityBillReminderEnabled = command.UtilityBillReminderEnabled;
        settings.UtilityBillReminderCron = NormalizeCron(command.UtilityBillReminderCron);
        settings.TimeZoneId = NormalizeTimeZone(command.TimeZoneId);
        settings.AiCategorySuggestionsEnabled = command.AiCategorySuggestionsEnabled;
    }
}
