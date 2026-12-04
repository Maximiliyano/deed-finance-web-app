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
    public async Task Validate_ValidCommand_PassesValidation()
    {
        var result = await _validator.TestValidateAsync(ValidCommand);
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task Validate_EmptyDescription_FailsValidation(string? description)
    {
        var command = ValidCommand with { Description = description! };
        var result = await _validator.TestValidateAsync(command);
        result.ShouldHaveValidationErrorFor(c => c.Description);
    }

    [Fact]
    public async Task Validate_DescriptionExceedsMaxLength_FailsValidation()
    {
        var command = ValidCommand with { Description = new string('a', 65) };
        var result = await _validator.TestValidateAsync(command);
        result.ShouldHaveValidationErrorFor(c => c.Description);
    }

    [Fact]
    public async Task Validate_NegativeBudgetAmount_FailsValidation()
    {
        var command = ValidCommand with { BudgetAmount = -1m };
        var result = await _validator.TestValidateAsync(command);
        result.ShouldHaveValidationErrorFor(c => c.BudgetAmount);
    }

    [Fact]
    public async Task Validate_CompletedAndCancelledTogether_FailsValidation()
    {
        var command = ValidCommand with { IsCompleted = true, IsCancelled = true };
        var result = await _validator.TestValidateAsync(command);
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
        var command = ValidCommand with { IsCompleted = completed, IsCancelled = cancelled };
        var result = await _validator.TestValidateAsync(command);
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task Validate_CurrencyNone_FailsValidation()
    {
        var command = ValidCommand with { BudgetCurrency = nameof(CurrencyType.None) };
        var result = await _validator.TestValidateAsync(command);
        result.ShouldHaveValidationErrorFor(c => c.BudgetCurrency);
    }
}
