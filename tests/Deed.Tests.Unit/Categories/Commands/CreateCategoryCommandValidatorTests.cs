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

    [Theory]
    [InlineData(" fa-house ", " #A855F7 ", 1500.75)]
    [InlineData(null, null, 0)]
    public async Task Validate_ValidOrEmptyOptionalFields_PassesValidation(
        string? icon,
        string? color,
        double limit)
    {
        // Arrange
        var command = ValidCommand with { Icon = icon, Color = color, MonthlyLimit = (decimal)limit };

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData("#ggggggg")]
    [InlineData("#ef4444ff")]
    public async Task Validate_InvalidColor_FailsValidation(string color)
    {
        // Arrange
        var command = ValidCommand with { Color = color };

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.Color);
    }

    [Theory]
    [InlineData("fa-<script>")]
    [InlineData("fa-aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task Validate_InvalidIcon_FailsValidation(string icon)
    {
        // Arrange
        var command = ValidCommand with { Icon = icon };

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.Icon);
    }

    [Fact]
    public async Task Validate_EmptyOrTooLongName_FailsValidation()
    {
        // Arrange
        var empty = ValidCommand with { Name = "" };
        var tooLong = ValidCommand with { Name = new string('a', 33) };

        // Act
        var emptyResult = await _validator.TestValidateAsync(empty);
        var longResult = await _validator.TestValidateAsync(tooLong);

        // Assert
        emptyResult.ShouldHaveValidationErrorFor(c => c.Name);
        longResult.ShouldHaveValidationErrorFor(c => c.Name);
    }

    [Fact]
    public async Task Validate_NameAlreadyExists_FailsValidation()
    {
        // Arrange
        _repository.AnyAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>()).Returns(true);

        // Act
        var result = await _validator.TestValidateAsync(ValidCommand);

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.Name);
    }

    [Fact]
    public async Task Validate_TypeNoneAndNegativeMonthlyLimit_FailsValidation()
    {
        // Arrange
        var command = ValidCommand with { Type = CategoryType.None, MonthlyLimit = -1m };

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.Type);
        result.ShouldHaveValidationErrorFor(c => c.MonthlyLimit);
    }
}
