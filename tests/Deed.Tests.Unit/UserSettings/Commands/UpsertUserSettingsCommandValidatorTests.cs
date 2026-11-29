using Deed.Application.UserSettings.Commands.Upsert;
using Deed.Domain.Enums;
using Deed.Application.Abstractions.Services;
using FluentValidation.TestHelper;
using NSubstitute;

namespace Deed.Tests.Unit.UserSettings.Commands;

public sealed class UpsertUserSettingsCommandValidatorTests
{
    private readonly ICronExpressionValidator _cron = Substitute.For<ICronExpressionValidator>();
    private readonly UpsertUserSettingsCommandValidator _validator;

    public UpsertUserSettingsCommandValidatorTests()
    {
        _cron.IsValid(Arg.Any<string?>()).Returns(true);
        _validator = new UpsertUserSettingsCommandValidator(_cron);
    }

    private static UpsertUserSettingsCommand ValidCommand => new(
        nameof(CurrencyType.UAH), false, null, false, null, false, null, false);

    [Fact]
    public async Task Validate_ValidCommand_PassesValidation()
    {
        var result = await _validator.TestValidateAsync(ValidCommand);
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task Validate_CurrencyNone_FailsValidation()
    {
        var command = ValidCommand with { Currency = nameof(CurrencyType.None) };
        var result = await _validator.TestValidateAsync(command);
        result.ShouldHaveValidationErrorFor(c => c.Currency);
    }

    [Fact]
    public async Task Validate_BalanceReminderCronExceedsMaxLength_FailsValidation()
    {
        var command = ValidCommand with { BalanceReminderCron = new string('a', 129) };
        var result = await _validator.TestValidateAsync(command);
        result.ShouldHaveValidationErrorFor(c => c.BalanceReminderCron);
    }

    [Fact]
    public async Task Validate_BalanceReminderCronAtMaxLength_PassesValidation()
    {
        var command = ValidCommand with { BalanceReminderCron = new string('a', 128) };
        var result = await _validator.TestValidateAsync(command);
        result.ShouldNotHaveValidationErrorFor(c => c.BalanceReminderCron);
    }

    [Fact]
    public async Task Validate_ExpenseReminderCronExceedsMaxLength_FailsValidation()
    {
        var command = ValidCommand with { ExpenseReminderCron = new string('a', 129) };
        var result = await _validator.TestValidateAsync(command);
        result.ShouldHaveValidationErrorFor(c => c.ExpenseReminderCron);
    }

    [Fact]
    public async Task Validate_ExpenseReminderCronAtMaxLength_PassesValidation()
    {
        var command = ValidCommand with { ExpenseReminderCron = new string('a', 128) };
        var result = await _validator.TestValidateAsync(command);
        result.ShouldNotHaveValidationErrorFor(c => c.ExpenseReminderCron);
    }

    [Fact]
    public async Task Validate_DebtReminderCronExceedsMaxLength_FailsValidation()
    {
        var command = ValidCommand with { DebtReminderCron = new string('a', 129) };
        var result = await _validator.TestValidateAsync(command);
        result.ShouldHaveValidationErrorFor(c => c.DebtReminderCron);
    }

    [Fact]
    public async Task Validate_DebtReminderCronAtMaxLength_PassesValidation()
    {
        var command = ValidCommand with { DebtReminderCron = new string('a', 128) };
        var result = await _validator.TestValidateAsync(command);
        result.ShouldNotHaveValidationErrorFor(c => c.DebtReminderCron);
    }

    [Fact]
    public async Task Validate_EnabledUtilityBillReminderWithInvalidCron_FailsValidation()
    {
        _cron.IsValid("bad").Returns(false);
        var command = ValidCommand with { UtilityBillReminderEnabled = true, UtilityBillReminderCron = "bad" };
        var result = await _validator.TestValidateAsync(command);
        result.ShouldHaveValidationErrorFor(c => c.UtilityBillReminderCron);
    }

    [Fact]
    public async Task Validate_EnabledUtilityBillReminderWithoutCron_FailsValidation()
    {
        _cron.IsValid(null).Returns(false);
        var command = ValidCommand with { UtilityBillReminderEnabled = true, UtilityBillReminderCron = null };
        var result = await _validator.TestValidateAsync(command);
        result.ShouldHaveValidationErrorFor(c => c.UtilityBillReminderCron);
    }

    [Fact]
    public async Task Validate_DisabledUtilityBillReminderWithoutCron_PassesValidation()
    {
        _cron.IsValid(Arg.Any<string?>()).Returns(false);
        var result = await _validator.TestValidateAsync(ValidCommand);
        result.ShouldNotHaveValidationErrorFor(c => c.UtilityBillReminderCron);
    }

    [Fact]
    public async Task Validate_UtilityBillReminderCronExceedsMaxLength_FailsValidation()
    {
        var command = ValidCommand with { UtilityBillReminderEnabled = true, UtilityBillReminderCron = new string('a', 129) };
        var result = await _validator.TestValidateAsync(command);
        result.ShouldHaveValidationErrorFor(c => c.UtilityBillReminderCron);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("UTC")]
    [InlineData("Europe/Kyiv")]
    public async Task Validate_KnownOrEmptyTimeZone_PassesValidation(string? zone)
    {
        var result = await _validator.TestValidateAsync(ValidCommand with { TimeZoneId = zone });
        result.ShouldNotHaveValidationErrorFor(c => c.TimeZoneId);
    }

    [Theory]
    [InlineData("Nowhere/Land")]
    [InlineData("GMT+2")]
    public async Task Validate_UnknownTimeZone_FailsValidation(string zone)
    {
        var result = await _validator.TestValidateAsync(ValidCommand with { TimeZoneId = zone });
        result.ShouldHaveValidationErrorFor(c => c.TimeZoneId);
    }

    [Fact]
    public async Task Validate_TimeZoneExceedsMaxLength_FailsValidation()
    {
        var result = await _validator.TestValidateAsync(ValidCommand with { TimeZoneId = new string('a', 65) });
        result.ShouldHaveValidationErrorFor(c => c.TimeZoneId);
    }
}
