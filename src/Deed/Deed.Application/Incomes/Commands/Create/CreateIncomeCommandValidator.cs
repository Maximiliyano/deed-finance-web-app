using Deed.Application.Categories;
using Deed.Application.Abstractions;
using Deed.Domain.Constants;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using FluentValidation;

namespace Deed.Application.Incomes.Commands.Create;

internal sealed class CreateIncomeCommandValidator : AbstractValidator<CreateIncomeCommand>
{
    public CreateIncomeCommandValidator(
        ICategoryRepository categoryRepository,
        IDateTimeProvider provider)
    {
        RuleFor(e => e.CategoryId)
            .MustBeCategoryOfType(categoryRepository, CategoryType.Incomes);

        RuleFor(i => i.Amount)
            .GreaterThanOrEqualTo(ValidationConstants.ZeroValue)
            .WithError(ValidationErrors.General.AmountMustBeGreaterThanZero);

        RuleFor(i => i.PaymentDate)
            .LessThanOrEqualTo(_ => provider.UtcNow)
            .WithError(ValidationErrors.General.PaymentDateInFuture);
    }
}
