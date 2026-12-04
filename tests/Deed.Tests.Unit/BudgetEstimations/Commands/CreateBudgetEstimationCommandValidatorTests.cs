using Deed.Application.BudgetEstimations.Commands.Create;
using Deed.Domain.Enums;
using FluentValidation.TestHelper;

namespace Deed.Tests.Unit.BudgetEstimations.Commands;

public sealed class CreateBudgetEstimationCommandValidatorTests
{
    private readonly CreateBudgetEstimationCommandValidator _validator = new();

    private static CreateBudgetEstimationCommand ValidCommand => new(
        "Rent", 500m, nameof(CurrencyType.UAH), null);

    [Fact]
    public async Task Validate_ZeroAmountAndDescriptionAtMaxLength_PassesValidation()
    {
        // Arrange
        var command = ValidCommand with { BudgetAmount = 0m, Description = new string('a', 64) };

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task Validate_InvalidFields_FailsEachProperty()
    {
        // Arrange
        var empty = ValidCommand with { Description = "", BudgetAmount = -1m, BudgetCurrency = nameof(CurrencyType.None) };
        var tooLong = ValidCommand with { Description = new string('a', 65) };

        // Act
        var emptyResult = await _validator.TestValidateAsync(empty);
        var longResult = await _validator.TestValidateAsync(tooLong);

        // Assert
        emptyResult.ShouldHaveValidationErrorFor(c => c.Description);
        emptyResult.ShouldHaveValidationErrorFor(c => c.BudgetAmount);
        emptyResult.ShouldHaveValidationErrorFor(c => c.BudgetCurrency);
        longResult.ShouldHaveValidationErrorFor(c => c.Description);
    }
}
