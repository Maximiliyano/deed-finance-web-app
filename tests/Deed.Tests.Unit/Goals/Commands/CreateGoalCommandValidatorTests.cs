using Deed.Application.Goals.Commands.Create;
using Deed.Domain.Enums;
using FluentValidation.TestHelper;

namespace Deed.Tests.Unit.Goals.Commands;

public sealed class CreateGoalCommandValidatorTests
{
    private readonly CreateGoalCommandValidator _validator = new();

    private static CreateGoalCommand ValidCommand => new(
        "Save for car", 10000m, nameof(CurrencyType.UAH), 0m, null, null);

    [Fact]
    public async Task Validate_ValidCommandAtMaxLengths_PassesValidation()
    {
        // Arrange
        var command = ValidCommand with { Title = new string('a', 64), Note = new string('a', 512) };

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task Validate_EmptyTitleOrTooLongTexts_FailsEachProperty()
    {
        // Arrange
        var empty = ValidCommand with { Title = "" };
        var tooLong = ValidCommand with { Title = new string('a', 65), Note = new string('a', 513) };

        // Act
        var emptyResult = await _validator.TestValidateAsync(empty);
        var longResult = await _validator.TestValidateAsync(tooLong);

        // Assert
        emptyResult.ShouldHaveValidationErrorFor(c => c.Title);
        longResult.ShouldHaveValidationErrorFor(c => c.Title);
        longResult.ShouldHaveValidationErrorFor(c => c.Note);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task Validate_NonPositiveTargetAmount_FailsValidation(decimal amount)
    {
        // Arrange
        var command = ValidCommand with { TargetAmount = amount };

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.TargetAmount);
    }

    [Fact]
    public async Task Validate_NoCurrencyAndNegativeCurrentAmount_FailsValidation()
    {
        // Arrange
        var command = ValidCommand with { Currency = nameof(CurrencyType.None), CurrentAmount = -1m };

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.Currency);
        result.ShouldHaveValidationErrorFor(c => c.CurrentAmount);
    }
}
