using Deed.Application.Abstractions;
using Deed.Application.Abstractions.Services;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using FluentValidation;

namespace Deed.Application.UserSettings.Commands.Upsert;

internal sealed class UpsertUserSettingsCommandValidator : AbstractValidator<UpsertUserSettingsCommand>
{
    private const int MaxCronLength = 128;

    public UpsertUserSettingsCommandValidator(ICronExpressionValidator cronValidator)
    {
        RuleFor(c => c.Currency)
            .Must(c => Enum.TryParse<CurrencyType>(c, out var pc) && !pc.Equals(CurrencyType.None))
            .WithError(ValidationErrors.General.InvalidCurrencyType);

        RuleFor(c => c.Theme)
            .Must(t => Enum.TryParse<ThemeType>(t, out _))
            .WithError(ValidationErrors.General.InvalidTheme);

        RuleFor(c => c.BalanceReminderCron)
            .MaximumLength(MaxCronLength);

        RuleFor(c => c.ExpenseReminderCron)
            .MaximumLength(MaxCronLength);

        RuleFor(c => c.DebtReminderCron)
            .MaximumLength(MaxCronLength);

        RuleFor(c => c.TimeZoneId)
            .MaximumLength(UserTimeZone.MaxLength)
            .Must(UserTimeZone.IsKnown)
            .WithError(ValidationErrors.General.InvalidTimeZone);

        RuleFor(c => c.UtilityBillReminderCron)
            .MaximumLength(MaxCronLength)
            .Must(cron => cronValidator.IsValid(cron))
            .When(c => c.UtilityBillReminderEnabled || !string.IsNullOrWhiteSpace(c.UtilityBillReminderCron))
            .WithError(ValidationErrors.General.InvalidCronExpression);
    }
}
