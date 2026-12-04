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
        // Arrange
        var command = ValidCommand;

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task Validate_NonPositiveAmountsOrIds_FailsEachProperty()
    {
        // Arrange
        var command = ValidCommand with { GoalId = 0, CapitalId = 0, Amount = 0m, GoalAmount = -5m };

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.GoalId);
        result.ShouldHaveValidationErrorFor(c => c.CapitalId);
        result.ShouldHaveValidationErrorFor(c => c.Amount);
        result.ShouldHaveValidationErrorFor(c => c.GoalAmount);
    }
}
