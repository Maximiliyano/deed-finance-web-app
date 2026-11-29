using Deed.Application.Categories.Commands.Create;
using Deed.Domain.Enums;
using Deed.Domain.Entities;
using Deed.Domain.Repositories;
using FluentValidation.TestHelper;
using NSubstitute;

namespace Deed.Tests.Unit.Categories.Commands;

public sealed class CreateCategoryCommandValidatorTests
{
    private readonly ICategoryRepository _repository = Substitute.For<ICategoryRepository>();
    private readonly CreateCategoryCommandValidator _validator;

    public CreateCategoryCommandValidatorTests()
    {
        _repository.AnyAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>()).Returns(false);
        _validator = new CreateCategoryCommandValidator(_repository);
    }

    private static CreateCategoryCommand ValidCommand => new(
        "Food", CategoryType.Expenses);

    [Fact]
    public async Task Validate_ValidCommand_PassesValidation()
    {
        var result = await _validator.TestValidateAsync(ValidCommand);
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("fa-cart-shopping")]
    [InlineData(" fa-house ")]
    [InlineData("")]
    [InlineData(null)]
    public async Task Validate_ValidOrEmptyIcon_PassesValidation(string? icon)
    {
        var result = await _validator.TestValidateAsync(ValidCommand with { Icon = icon });
        result.ShouldNotHaveValidationErrorFor(c => c.Icon);
    }

    [Theory]
    [InlineData("#ef4444")]
    [InlineData(" #A855F7 ")]
    [InlineData("")]
    [InlineData(null)]
    public async Task Validate_ValidOrEmptyColor_PassesValidation(string? color)
    {
        var result = await _validator.TestValidateAsync(ValidCommand with { Color = color });
        result.ShouldNotHaveValidationErrorFor(c => c.Color);
    }

    [Theory]
    [InlineData("red")]
    [InlineData("#fff")]
    [InlineData("#ggggggg")]
    [InlineData("ef4444")]
    [InlineData("#ef4444ff")]
    public async Task Validate_InvalidColor_FailsValidation(string color)
    {
        var result = await _validator.TestValidateAsync(ValidCommand with { Color = color });
        result.ShouldHaveValidationErrorFor(c => c.Color);
    }

    [Theory]
    [InlineData("cart")]
    [InlineData("fa-Cart")]
    [InlineData("fa-<script>")]
    [InlineData("fa-aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task Validate_InvalidIcon_FailsValidation(string icon)
    {
        var result = await _validator.TestValidateAsync(ValidCommand with { Icon = icon });
        result.ShouldHaveValidationErrorFor(c => c.Icon);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task Validate_EmptyName_FailsValidation(string? name)
    {
        var command = ValidCommand with { Name = name! };
        var result = await _validator.TestValidateAsync(command);
        result.ShouldHaveValidationErrorFor(c => c.Name);
    }

    [Fact]
    public async Task Validate_NameExceedsMaxLength_FailsValidation()
    {
        var command = ValidCommand with { Name = new string('a', 33) };
        var result = await _validator.TestValidateAsync(command);
        result.ShouldHaveValidationErrorFor(c => c.Name);
    }

    [Fact]
    public async Task Validate_NameAlreadyExists_FailsValidation()
    {
        _repository.AnyAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>()).Returns(true);
        var result = await _validator.TestValidateAsync(ValidCommand);
        result.ShouldHaveValidationErrorFor(c => c.Name);
    }

    [Fact]
    public async Task Validate_CategoryTypeNone_FailsValidation()
    {
        var command = ValidCommand with { Type = CategoryType.None };
        var result = await _validator.TestValidateAsync(command);
        result.ShouldHaveValidationErrorFor(c => c.Type);
    }

    [Fact]
    public async Task Validate_NegativeMonthlyLimit_FailsValidation()
    {
        var command = ValidCommand with { MonthlyLimit = -1m };
        var result = await _validator.TestValidateAsync(command);
        result.ShouldHaveValidationErrorFor(c => c.MonthlyLimit);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1500.75)]
    public async Task Validate_NonNegativeMonthlyLimit_PassesValidation(double limit)
    {
        var command = ValidCommand with { MonthlyLimit = (decimal)limit };
        var result = await _validator.TestValidateAsync(command);
        result.ShouldNotHaveValidationErrorFor(c => c.MonthlyLimit);
    }
}
