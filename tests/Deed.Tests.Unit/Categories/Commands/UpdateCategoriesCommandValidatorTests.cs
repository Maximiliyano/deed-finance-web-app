using Deed.Application.Categories.Commands.UpdateRange;
using Deed.Application.Categories.Requests;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.Categories.Commands;

public sealed class UpdateCategoriesCommandValidatorTests
{
    private readonly ICategoryRepository _repository = Substitute.For<ICategoryRepository>();
    private readonly UpdateCategoriesCommandValidator _validator;

    public UpdateCategoriesCommandValidatorTests()
    {
        _repository
            .GetAllAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Category>
            {
                new(1) { Name = "Gifts", Type = CategoryType.Expenses },
                new(2) { Name = "Gifts", Type = CategoryType.Incomes },
                new(3) { Name = "Food", Type = CategoryType.Expenses },
                new(4) { Name = "Salary", Type = CategoryType.Incomes }
            });
        _validator = new UpdateCategoriesCommandValidator(_repository);
    }

    [Theory]
    [InlineData(1, "Gifts", CategoryType.Expenses)]
    [InlineData(2, "Gifts", CategoryType.Incomes)]
    [InlineData(1, null, null)]
    [InlineData(3, "Dining", null)]
    [InlineData(3, "food", null)]
    [InlineData(4, "Salary", CategoryType.Expenses)]
    public async Task Validate_UnchangedOrFreeName_Passes(
        int id,
        string? name,
        CategoryType? type)
    {
        // Arrange
        var command = new UpdateCategoriesCommand([new UpdateCategoryRequest(id, name ?? StoredName(id), type, Icon: "fa-gift", Color: "#ef4444")]);

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData(3, "Gifts", null)]
    [InlineData(3, "gifts", null)]
    [InlineData(4, "Gifts", null)]
    [InlineData(1, "Gifts", CategoryType.Incomes)]
    public async Task Validate_NameTakenInTheFinalType_Fails(
        int id,
        string name,
        CategoryType? type)
    {
        // Arrange
        var command = new UpdateCategoriesCommand([new UpdateCategoryRequest(id, name, type)]);

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task Validate_TwoCategoriesRenamedToTheSameName_Fails()
    {
        // Arrange
        var command = new UpdateCategoriesCommand([
            new UpdateCategoryRequest(1, "Travel", null),
            new UpdateCategoryRequest(3, "Travel", null)
        ]);

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task Validate_NamesSwappedInOneRequest_Passes()
    {
        // Arrange
        _repository
            .GetAllAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Category>
            {
                new(1) { Name = "A", Type = CategoryType.Expenses },
                new(2) { Name = "B", Type = CategoryType.Expenses }
            });
        var command = new UpdateCategoriesCommand([
            new UpdateCategoryRequest(1, "B", null),
            new UpdateCategoryRequest(2, "A", null)
        ]);

        // Act
        var result = await _validator.ValidateAsync(command);

        // Assert
        result.IsValid.Should().BeTrue();
    }

    private static string StoredName(int id) => id switch
    {
        1 or 2 => "Gifts",
        3 => "Food",
        _ => "Salary"
    };
}
