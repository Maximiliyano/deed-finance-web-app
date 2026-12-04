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
        // Arrange
        var command = ValidCommand;

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task Validate_CurrencyNone_FailsValidation()
    {
        // Arrange
        var command = ValidCommand with { Currency = nameof(CurrencyType.None) };

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.Currency);
    }

    [Fact]
    public async Task Validate_ReminderCronsAroundMaxLength_FailOnlyAboveIt()
    {
        // Arrange
        var atMax = ValidCommand with
        {
            BalanceReminderCron = new string('a', 128),
            ExpenseReminderCron = new string('a', 128),
            DebtReminderCron = new string('a', 128)
        };
        var above = ValidCommand with
        {
            BalanceReminderCron = new string('a', 129),
            ExpenseReminderCron = new string('a', 129),
            DebtReminderCron = new string('a', 129)
        };

        // Act
        var okResult = await _validator.TestValidateAsync(atMax);
        var failResult = await _validator.TestValidateAsync(above);

        // Assert
        okResult.ShouldNotHaveAnyValidationErrors();
        failResult.ShouldHaveValidationErrorFor(c => c.BalanceReminderCron);
        failResult.ShouldHaveValidationErrorFor(c => c.ExpenseReminderCron);
        failResult.ShouldHaveValidationErrorFor(c => c.DebtReminderCron);
    }

    [Theory]
    [InlineData("bad")]
    [InlineData(null)]
    public async Task Validate_EnabledUtilityBillReminderWithInvalidCron_FailsValidation(string? cron)
    {
        // Arrange
        _cron.IsValid(cron).Returns(false);
        var command = ValidCommand with { UtilityBillReminderEnabled = true, UtilityBillReminderCron = cron };

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.UtilityBillReminderCron);
    }

    [Fact]
    public async Task Validate_DisabledUtilityBillReminderIgnoresTheCron()
    {
        // Arrange
        _cron.IsValid(Arg.Any<string?>()).Returns(false);

        // Act
        var result = await _validator.TestValidateAsync(ValidCommand);

        // Assert
        result.ShouldNotHaveValidationErrorFor(c => c.UtilityBillReminderCron);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("Europe/Kyiv", true)]
    [InlineData("Nowhere/Land", false)]
    [InlineData("GMT+2", false)]
    public async Task Validate_TimeZone_OnlyKnownOrEmptyPasses(
        string? zone,
        bool valid)
    {
        // Arrange
        var command = ValidCommand with { TimeZoneId = zone };

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        if (valid)
        {
            result.ShouldNotHaveValidationErrorFor(c => c.TimeZoneId);
        }
        else
        {
            result.ShouldHaveValidationErrorFor(c => c.TimeZoneId);
        }
    }
}
