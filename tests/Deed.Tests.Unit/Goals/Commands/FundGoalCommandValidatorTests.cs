using Deed.Application.Goals.Commands.Fund;
using FluentValidation.TestHelper;

namespace Deed.Tests.Unit.Goals.Commands;

public sealed class FundGoalCommandValidatorTests
{
    private readonly FundGoalCommandValidator _validator = new();

    private static FundGoalCommand ValidCommand => new(1, 2, 100m, 2.5m);

    [Fact]
    public async Task Validate_ValidCommand_PassesValidation()
    {
        var result = await _validator.TestValidateAsync(ValidCommand);
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Validate_NonPositiveAmount_FailsValidation(double amount)
    {
        var command = ValidCommand with { Amount = (decimal)amount };
        var result = await _validator.TestValidateAsync(command);
        result.ShouldHaveValidationErrorFor(c => c.Amount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task Validate_NonPositiveGoalAmount_FailsValidation(double amount)
    {
        var command = ValidCommand with { GoalAmount = (decimal)amount };
        var result = await _validator.TestValidateAsync(command);
        result.ShouldHaveValidationErrorFor(c => c.GoalAmount);
    }

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 0)]
    public async Task Validate_InvalidIds_FailsValidation(
        int goalId,
        int capitalId)
    {
        var command = ValidCommand with { GoalId = goalId, CapitalId = capitalId };
        var result = await _validator.TestValidateAsync(command);
        Assert.False(result.IsValid);
    }
}
