using Deed.Application.UtilityBills.Commands.Pay;
using FluentValidation.TestHelper;

namespace Deed.Tests.Unit.UtilityBills.Commands;

public sealed class PayUtilityBillCommandValidatorTests
{
    private readonly PayUtilityBillCommandValidator _validator = new();

    [Fact]
    public async Task Validate_ValidCommand_PassesValidation()
    {
        var command = new PayUtilityBillCommand(1, 100m, null);
        var result = await _validator.TestValidateAsync(command);
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task Validate_ZeroId_FailsValidation()
    {
        var command = new PayUtilityBillCommand(0, 100m, null);
        var result = await _validator.TestValidateAsync(command);
        result.ShouldHaveValidationErrorFor(c => c.Id);
    }

    [Fact]
    public async Task Validate_ZeroAmount_FailsValidation()
    {
        var command = new PayUtilityBillCommand(1, 0m, null);
        var result = await _validator.TestValidateAsync(command);
        result.ShouldHaveValidationErrorFor(c => c.Amount);
    }

    [Fact]
    public async Task Validate_NegativeAmount_FailsValidation()
    {
        var command = new PayUtilityBillCommand(1, -5m, null);
        var result = await _validator.TestValidateAsync(command);
        result.ShouldHaveValidationErrorFor(c => c.Amount);
    }

    [Fact]
    public async Task Validate_MeterReadingWithoutAmount_PassesValidation()
    {
        var command = new PayUtilityBillCommand(1, 0m, null, 1350m);
        var result = await _validator.TestValidateAsync(command);
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task Validate_NegativeMeterReading_FailsValidation()
    {
        var command = new PayUtilityBillCommand(1, 0m, null, -1m);
        var result = await _validator.TestValidateAsync(command);
        result.ShouldHaveValidationErrorFor(c => c.MeterReading);
    }

    [Fact]
    public async Task Validate_MeterReadingAtUpperBound_FailsValidation()
    {
        var command = new PayUtilityBillCommand(1, 0m, null, 1_000_000_000_000m);
        var result = await _validator.TestValidateAsync(command);
        result.ShouldHaveValidationErrorFor(c => c.MeterReading);
    }

    [Fact]
    public async Task Validate_ZeroMeterReading_FailsValidation()
    {
        var command = new PayUtilityBillCommand(1, 0m, null, 0m);
        var result = await _validator.TestValidateAsync(command);
        result.ShouldHaveValidationErrorFor(c => c.MeterReading);
    }

    [Fact]
    public async Task Validate_PositivePreviousMeterReading_PassesValidation()
    {
        var command = new PayUtilityBillCommand(1, 0m, null, 6693m, 6692m);
        var result = await _validator.TestValidateAsync(command);
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Validate_NonPositivePreviousMeterReading_FailsValidation(double previous)
    {
        var command = new PayUtilityBillCommand(1, 0m, null, 6693m, (decimal)previous);
        var result = await _validator.TestValidateAsync(command);
        result.ShouldHaveValidationErrorFor(c => c.PreviousMeterReading);
    }

    [Fact]
    public async Task Validate_PreviousMeterReadingAtUpperBound_FailsValidation()
    {
        var command = new PayUtilityBillCommand(1, 0m, null, 6693m, 1_000_000_000_000m);
        var result = await _validator.TestValidateAsync(command);
        result.ShouldHaveValidationErrorFor(c => c.PreviousMeterReading);
    }
}
