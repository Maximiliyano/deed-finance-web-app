using Deed.Application.Incomes.Commands.Create;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using FluentValidation.TestHelper;
using NSubstitute;

namespace Deed.Tests.Unit.Incomes.Commands;

public sealed class CreateIncomeCommandValidatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    private readonly ICategoryRepository _categoryRepository = Substitute.For<ICategoryRepository>();
    private readonly IDateTimeProvider _provider = Substitute.For<IDateTimeProvider>();
    private readonly CreateIncomeCommandValidator _validator;

    public CreateIncomeCommandValidatorTests()
    {
        _categoryRepository.GetAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>())
            .Returns(new Category { Name = "Salary", Type = CategoryType.Incomes });
        _provider.UtcNow.Returns(Now);
        _validator = new CreateIncomeCommandValidator(_categoryRepository, _provider);
    }

    private static CreateIncomeCommand ValidCommand => new(
        1, 1, 500m, Now.AddMinutes(-1), null, new List<string>());

    [Fact]
    public async Task Validate_PaymentDateInPast_PassesValidation()
    {
        var command = ValidCommand with { PaymentDate = Now.AddDays(-30) };
        var result = await _validator.TestValidateAsync(command);
        result.ShouldNotHaveValidationErrorFor(c => c.PaymentDate);
    }

    [Fact]
    public async Task Validate_PaymentDateNow_PassesValidation()
    {
        var command = ValidCommand with { PaymentDate = Now };
        var result = await _validator.TestValidateAsync(command);
        result.ShouldNotHaveValidationErrorFor(c => c.PaymentDate);
    }

    [Fact]
    public async Task Validate_PaymentDateInFuture_FailsValidation()
    {
        var command = ValidCommand with { PaymentDate = Now.AddMinutes(1) };
        var result = await _validator.TestValidateAsync(command);
        result.ShouldHaveValidationErrorFor(c => c.PaymentDate);
    }

    [Fact]
    public async Task Validate_ValidCommand_PassesValidation()
    {
        var result = await _validator.TestValidateAsync(ValidCommand);
        result.ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task Validate_CategoryNotFound_FailsValidation()
    {
        _categoryRepository.GetAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>()).Returns((Category?)null);
        var result = await _validator.TestValidateAsync(ValidCommand);
        result.ShouldHaveValidationErrorFor(c => c.CategoryId);
    }

    [Fact]
    public async Task Validate_WrongCategoryType_FailsValidation()
    {
        _categoryRepository.GetAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>())
            .Returns(new Category { Name = "Food", Type = CategoryType.Expenses });
        var result = await _validator.TestValidateAsync(ValidCommand);
        result.ShouldHaveValidationErrorFor(c => c.CategoryId);
    }

    [Fact]
    public async Task Validate_NegativeAmount_FailsValidation()
    {
        var command = ValidCommand with { Amount = -1m };
        var result = await _validator.TestValidateAsync(command);
        result.ShouldHaveValidationErrorFor(c => c.Amount);
    }

    [Fact]
    public async Task Validate_ZeroAmount_PassesValidation()
    {
        var command = ValidCommand with { Amount = 0m };
        var result = await _validator.TestValidateAsync(command);
        result.ShouldNotHaveValidationErrorFor(c => c.Amount);
    }
}
