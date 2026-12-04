using Deed.Application.Auth;
using Deed.Application.UtilityBills.Commands.Create;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;
using FluentValidation.TestHelper;
using NSubstitute;

namespace Deed.Tests.Unit.UtilityBills.Commands;

public sealed class CreateUtilityBillCommandValidatorTests
{
    private readonly ICapitalRepository _capitalRepository = Substitute.For<ICapitalRepository>();
    private readonly ICategoryRepository _categoryRepository = Substitute.For<ICategoryRepository>();
    private readonly IUser _user = Substitute.For<IUser>();
    private readonly CreateUtilityBillCommandValidator _validator;

    public CreateUtilityBillCommandValidatorTests()
    {
        _user.Id.Returns("testuser");
        _capitalRepository.AnyAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(true);
        _categoryRepository.GetAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>())
            .Returns(new Category { Name = "Utilities", Type = CategoryType.Expenses });
        _validator = new CreateUtilityBillCommandValidator(_capitalRepository, _categoryRepository, _user);
    }

    private static CreateUtilityBillCommand ValidCommand => new(
        "Electric", 500m, nameof(CurrencyType.UAH), 15, 1, 7, true);

    [Fact]
    public async Task Validate_CapitalNotOwnedOrMissing_FailsValidation()
    {
        // Arrange
        _capitalRepository.AnyAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(false);

        // Act
        var result = await _validator.TestValidateAsync(ValidCommand);

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.CapitalId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(CategoryType.Incomes)]
    public async Task Validate_MissingOrIncomeCategory_FailsValidation(CategoryType? type)
    {
        // Arrange
        Category? category = type is null ? null : new Category { Name = "Salary", Type = type.Value };
        _categoryRepository.GetAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>()).Returns(category);

        // Act
        var result = await _validator.TestValidateAsync(ValidCommand);

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.CategoryId);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(31)]
    public async Task Validate_DueDayAtBounds_PassesValidation(int day)
    {
        // Arrange
        var command = ValidCommand with { DueDayOfMonth = day, UnitPrice = 4.32m, Unit = "kWh" };

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Theory]
    [InlineData(0)]
    public async Task Validate_DueDayOutOfRange_FailsValidation(int day)
    {
        // Arrange
        var command = ValidCommand with { DueDayOfMonth = day };

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.DueDayOfMonth);
    }

    [Fact]
    public async Task Validate_InvalidScalarFields_FailsEachProperty()
    {
        // Arrange
        var command = ValidCommand with
        {
            Name = "",
            EstimatedAmount = -1m,
            Currency = nameof(CurrencyType.None),
            CapitalId = 0,
            CategoryId = 0
        };
        var tooLong = ValidCommand with { Name = new string('a', 65) };

        // Act
        var result = await _validator.TestValidateAsync(command);
        var longResult = await _validator.TestValidateAsync(tooLong);

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.Name);
        result.ShouldHaveValidationErrorFor(c => c.EstimatedAmount);
        result.ShouldHaveValidationErrorFor(c => c.Currency);
        result.ShouldHaveValidationErrorFor(c => c.CapitalId);
        result.ShouldHaveValidationErrorFor(c => c.CategoryId);
        longResult.ShouldHaveValidationErrorFor(c => c.Name);
    }

    [Theory]
    [InlineData(0)]
    public async Task Validate_UnitPriceOutOfRange_FailsValidation(int unitPrice)
    {
        // Arrange
        var command = ValidCommand with { UnitPrice = unitPrice };

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.UnitPrice);
    }

    [Fact]
    public async Task Validate_UnitLongerThanSixteen_FailsValidation()
    {
        // Arrange
        var command = ValidCommand with { UnitPrice = 1m, Unit = new string('m', 17) };

        // Act
        var result = await _validator.TestValidateAsync(command);

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.Unit);
    }
}
