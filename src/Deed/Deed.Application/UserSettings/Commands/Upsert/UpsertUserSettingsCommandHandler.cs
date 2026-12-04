using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Domain.Enums;
using UserSettingsEntity = Deed.Domain.Entities.UserSettings;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.UserSettings.Commands.Upsert;

internal sealed class UpsertUserSettingsCommandHandler(
    IUserSettingsRepository repository,
    IUnitOfWork unitOfWork,
    IUser user)
    : ICommandHandler<UpsertUserSettingsCommand>
{
    public async Task<Result> Handle(
        UpsertUserSettingsCommand command,
        CancellationToken cancellationToken)
    {
        var existing = await repository.GetAsync(user.Id, cancellationToken).ConfigureAwait(false);

        if (existing is null)
        {
            var entity = command.ToEntity();
            entity.Email = user.IsImpersonating ? null : user.Email;
            repository.Create(entity);
        }
        else
        {
            if (HasNoChanges(command, existing))
            {
                return Result.Success();
            }

            existing.Currency = Enum.Parse<CurrencyType>(command.Currency);
            existing.Theme = Enum.Parse<ThemeType>(command.Theme);
            existing.BalanceReminderEnabled = command.BalanceReminderEnabled;
            existing.BalanceReminderCron = command.BalanceReminderCron;
            existing.ExpenseReminderEnabled = command.ExpenseReminderEnabled;
            existing.ExpenseReminderCron = command.ExpenseReminderCron;
            existing.DebtReminderEnabled = command.DebtReminderEnabled;
            existing.DebtReminderCron = command.DebtReminderCron;
            existing.UtilityBillReminderEnabled = command.UtilityBillReminderEnabled;
            existing.UtilityBillReminderCron = UserSettingsExtensions.NormalizeCron(command.UtilityBillReminderCron);
            existing.TimeZoneId = UserSettingsExtensions.NormalizeTimeZone(command.TimeZoneId);
            existing.EmailNotificationsEnabled = command.EmailNotificationsEnabled;
            existing.BankAlertsEmailEnabled = command.BankAlertsEmailEnabled;
            existing.AiCategorySuggestionsEnabled = command.AiCategorySuggestionsEnabled;

            if (!user.IsImpersonating)
            {
                existing.Email = user.Email;
            }

            repository.Update(existing);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Information("UserSettings upserted for {User}", user.Id);

        return Result.Success();
    }

    private bool HasNoChanges(
        UpsertUserSettingsCommand command,
        UserSettingsEntity existing) =>
        existing.Currency == Enum.Parse<CurrencyType>(command.Currency) &&
        existing.Theme == Enum.Parse<ThemeType>(command.Theme) &&
        existing.BalanceReminderEnabled == command.BalanceReminderEnabled &&
        existing.BalanceReminderCron == command.BalanceReminderCron &&
        existing.ExpenseReminderEnabled == command.ExpenseReminderEnabled &&
        existing.ExpenseReminderCron == command.ExpenseReminderCron &&
        existing.DebtReminderEnabled == command.DebtReminderEnabled &&
        existing.DebtReminderCron == command.DebtReminderCron &&
        existing.UtilityBillReminderEnabled == command.UtilityBillReminderEnabled &&
        existing.UtilityBillReminderCron == UserSettingsExtensions.NormalizeCron(command.UtilityBillReminderCron) &&
        existing.TimeZoneId == UserSettingsExtensions.NormalizeTimeZone(command.TimeZoneId) &&
        existing.EmailNotificationsEnabled == command.EmailNotificationsEnabled &&
        existing.BankAlertsEmailEnabled == command.BankAlertsEmailEnabled &&
        existing.AiCategorySuggestionsEnabled == command.AiCategorySuggestionsEnabled &&
        (user.IsImpersonating || existing.Email == user.Email);
}
