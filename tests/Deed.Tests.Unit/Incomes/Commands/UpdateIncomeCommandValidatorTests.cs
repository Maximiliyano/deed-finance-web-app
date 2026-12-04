using Deed.Application.Incomes.Commands.Update;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using FluentValidation.TestHelper;
using NSubstitute;

namespace Deed.Tests.Unit.Incomes.Commands;

public sealed class UpdateIncomeCommandValidatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    private readonly ICategoryRepository _categoryRepository = Substitute.For<ICategoryRepository>();
    private readonly IDateTimeProvider _provider = Substitute.For<IDateTimeProvider>();
    private readonly UpdateIncomeCommandValidator _validator;

    public UpdateIncomeCommandValidatorTests()
    {
        _provider.UtcNow.Returns(Now);
        _validator = new UpdateIncomeCommandValidator(_categoryRepository, _provider);
    }

    [Fact]
    public async Task Validate_PaymentDateInPast_PassesValidation()
    {
        // Act
        var result = await _validator.TestValidateAsync(new UpdateIncomeCommand(1, PaymentDate: Now.AddDays(-3)));

        // Assert
        result.ShouldNotHaveValidationErrorFor(c => c.PaymentDate);
    }

    [Fact]
    public async Task Validate_PaymentDateInFuture_FailsValidation()
    {
        // Act
        var result = await _validator.TestValidateAsync(new UpdateIncomeCommand(1, PaymentDate: Now.AddDays(1)));

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.PaymentDate);
    }

    [Fact]
    public async Task Validate_NoPaymentDate_PassesValidation()
    {
        // Act
        var result = await _validator.TestValidateAsync(new UpdateIncomeCommand(1));

        // Assert
        result.ShouldNotHaveValidationErrorFor(c => c.PaymentDate);
    }

    [Fact]
    public async Task Validate_IncomeCategory_PassesValidation()
    {
        // Arrange
        _categoryRepository.GetAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>())
            .Returns(new Category { Name = "Salary", Type = CategoryType.Incomes });

        // Act
        var result = await _validator.TestValidateAsync(new UpdateIncomeCommand(1, CategoryId: 2));

        // Assert
        result.ShouldNotHaveValidationErrorFor(c => c.CategoryId);
    }

    [Fact]
    public async Task Validate_ExpenseCategory_FailsValidation()
    {
        // Arrange
        _categoryRepository.GetAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>())
            .Returns(new Category { Name = "Food", Type = CategoryType.Expenses });

        // Act
        var result = await _validator.TestValidateAsync(new UpdateIncomeCommand(1, CategoryId: 2));

        // Assert
        result.ShouldHaveValidationErrorFor(c => c.CategoryId);
    }

    [Fact]
    public async Task Validate_NoCategoryProvided_PassesValidation()
    {
        // Act
        var result = await _validator.TestValidateAsync(new UpdateIncomeCommand(1));

        // Assert
        result.ShouldNotHaveAnyValidationErrors();
    }
}
