using Deed.Application.Abstractions.Caching;
using Deed.Application.Categories.Commands.UpdateRange;
using Deed.Application.Categories.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.Categories.Commands;

public sealed class UpdateCategoriesQueryHandlerTests
{
    private readonly ICategoryRepository _repositoryMock = Substitute.For<ICategoryRepository>();
    private readonly IUnitOfWork _unitOfWorkMock = Substitute.For<IUnitOfWork>();
    private readonly ICacheService _cacheMock = Substitute.For<ICacheService>();

    private readonly UpdateCategoriesCommandHandler _handler;

    public UpdateCategoriesQueryHandlerTests()
    {
        _handler = new UpdateCategoriesCommandHandler(_repositoryMock, _unitOfWorkMock, _cacheMock);
    }

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenCategoriesNotFound()
    {
        // Arrange
        var command = new UpdateCategoriesCommand([
            new(1, null, null)
        ]);

        _repositoryMock
            .GetAllAsync(Arg.Any<CategoriesByQuerySpecification>())
            .Returns([]);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().ContainSingle()
            .Which.Should().Be(DomainErrors.General.NotFound("category"));

        await _repositoryMock.Received(1).GetAllAsync(Arg.Is<CategoriesByQuerySpecification>(spec => spec.Tracking == true));
        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _cacheMock.DidNotReceive().RemoveAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenCategoryHaveNothingToUpdate()
    {
        // Arrange
        const int id = 1;

        var category = new Category(id) { Name = "Test", Type = CategoryType.Expenses };
        var command = new UpdateCategoriesCommand([
            new(id, category.Name, category.Type)
        ]);
        _repositoryMock
            .GetAllAsync(Arg.Any<CategoriesByQuerySpecification>())
            .Returns([category]);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();

        await _repositoryMock.Received(1).GetAllAsync(Arg.Any<CategoriesByQuerySpecification>());
        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _cacheMock.Received(CacheKeys.AllCategoryKeys().Count()).RemoveAsync(Arg.Is<string>(k => k.StartsWith(CacheKeys.Categories)), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("New Category", CategoryType.Expenses, 1.0)]
    [InlineData(null, CategoryType.Incomes, 1.0)]
    [InlineData("New Category", null, 1.0)]
    [InlineData("New Category", CategoryType.Expenses, null)]
    [InlineData("New Category", CategoryType.Incomes, 0.0)]
    [InlineData(null, null, null)]
    public async Task Handle_ShouldUpdateCategorySuccessfully(
        string? name,
        CategoryType? type,
        double? monthlyLimit)
    {
        // Arrange
        const int id = 1;
        const string oldName = "Old Category";
        const CategoryType oldType = CategoryType.Expenses;
        const decimal oldMonthlyLimit = 1.2m;

        var category = new Category(id)
        {
            Name = oldName,
            Type = oldType,
            MonthlyLimit = oldMonthlyLimit
        };

        decimal? newMonthlyLimit = monthlyLimit is null ? null : (decimal)monthlyLimit;
        var command = new UpdateCategoriesCommand([
            new(id, name, type, newMonthlyLimit)
        ]);

        _repositoryMock
            .GetAllAsync(Arg.Any<CategoriesByQuerySpecification>())
            .Returns([category]);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();

        category.Name.Should().Be(name ?? oldName);
        category.Type.Should().Be(type ?? oldType);
        category.MonthlyLimit.Should().Be(newMonthlyLimit ?? oldMonthlyLimit);

        await _repositoryMock.Received(1).GetAllAsync(Arg.Any<CategoriesByQuerySpecification>());
        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("#3b82f6", "#3B82F6")]
    [InlineData(" #3b82f6 ", "#3B82F6")]
    [InlineData(null, null)]
    [InlineData("", null)]
    public async Task Handle_ShouldSetOrClearColor(
        string? color,
        string? expected)
    {
        // Arrange
        var category = new Category(1) { Name = "Test", Type = CategoryType.Expenses, Color = "#ef4444" };
        var command = new UpdateCategoriesCommand([
            new(1, category.Name, category.Type, null, null, color)
        ]);

        _repositoryMock
            .GetAllAsync(Arg.Any<CategoriesByQuerySpecification>())
            .Returns([category]);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        category.Color.Should().Be(expected);
    }

    [Theory]
    [InlineData("fa-house", "fa-house")]
    [InlineData(" fa-house ", "fa-house")]
    [InlineData(null, null)]
    [InlineData("", null)]
    public async Task Handle_ShouldSetOrClearIcon(
        string? icon,
        string? expected)
    {
        // Arrange
        var category = new Category(1) { Name = "Test", Type = CategoryType.Expenses, Icon = "fa-car" };
        var command = new UpdateCategoriesCommand([
            new(1, category.Name, category.Type, null, icon)
        ]);

        _repositoryMock
            .GetAllAsync(Arg.Any<CategoriesByQuerySpecification>())
            .Returns([category]);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        category.Icon.Should().Be(expected);
    }
}
