using Deed.Application.Goals.Commands.Update;
using Deed.Domain.Enums;
using FluentValidation.TestHelper;

namespace Deed.Tests.Unit.Goals.Commands;

public sealed class UpdateGoalCommandValidatorTests
{
    private readonly UpdateGoalCommandValidator _validator = new();

    private static UpdateGoalCommand ValidCommand => new(
        1, "Save for car", 10000m, nameof(CurrencyType.UAH), 0m, null, null, false);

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
    public async Task Validate_InvalidFields_FailsEachProperty()
    {
        // Arrange
        var command = ValidCommand with
        {
            Title = "",
            TargetAmount = 0m,
            Currency = nameof(CurrencyType.None),
            CurrentAmount = -1m,
            Note = new string('a', 513)
        };

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.Title);
        result.ShouldHaveValidationErrorFor(c => c.TargetAmount);
        result.ShouldHaveValidationErrorFor(c => c.Currency);
        result.ShouldHaveValidationErrorFor(c => c.CurrentAmount);
        result.ShouldHaveValidationErrorFor(c => c.Note);
    }

    [Fact]
    public async Task Validate_TitleAboveMaxLength_FailsValidation()
    {
        // Arrange
        var command = ValidCommand with { Title = new string('a', 65) };

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.Title);
    }
}
