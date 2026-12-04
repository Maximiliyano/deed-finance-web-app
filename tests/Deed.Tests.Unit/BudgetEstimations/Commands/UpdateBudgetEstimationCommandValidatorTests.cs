using Deed.Application.BudgetEstimations.Commands.Update;
using Deed.Domain.Enums;
using FluentAssertions;
using FluentValidation.TestHelper;

namespace Deed.Tests.Unit.BudgetEstimations.Commands;

public sealed class UpdateBudgetEstimationCommandValidatorTests
{
    private readonly UpdateBudgetEstimationCommandValidator _validator = new();

    private static UpdateBudgetEstimationCommand ValidCommand => new(
        1, "Rent", 500m, nameof(CurrencyType.UAH), null, false);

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

    [Fact]
    public async Task Validate_CompletedAndCancelledTogether_FailsValidation()
    {
        // Arrange
        var command = ValidCommand with { IsCompleted = true, IsCancelled = true };

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.Errors.Should().ContainSingle(e => e.ErrorCode == "BudgetEstimation.CompletedAndCancelled");
    }

    [Theory]
    [InlineData(true, null)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Validate_CompletedOrCancelledAlone_PassesValidation(
        bool completed,
        bool? cancelled)
    {
        // Arrange
        var command = ValidCommand with { IsCompleted = completed, IsCancelled = cancelled };

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }
}
