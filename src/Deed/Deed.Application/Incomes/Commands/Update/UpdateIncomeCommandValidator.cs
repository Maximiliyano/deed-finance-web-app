using Deed.Application.Categories;
using Deed.Application.Abstractions;
using Deed.Domain.Constants;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using FluentValidation;

namespace Deed.Application.Incomes.Commands.Update;

internal sealed class UpdateIncomeCommandValidator : AbstractValidator<UpdateIncomeCommand>
{
    public UpdateIncomeCommandValidator(
        ICategoryRepository categoryRepository,
        IDateTimeProvider provider)
    {
        RuleFor(e => e.Amount)
            .GreaterThanOrEqualTo(ValidationConstants.ZeroValue)
            .WithError(ValidationErrors.General.AmountMustBeGreaterThanZero)
            .When(e => e.Amount.HasValue);

        RuleFor(e => e.Purpose)
            .MaximumLength(ValidationConstants.MaxLengthPurpose)
            .When(e => e.Purpose is not null);

        RuleForEach(e => e.TagNames)
            .MaximumLength(ValidationConstants.MaxLengthTagName)
            .When(e => e.TagNames is not null);

        RuleFor(e => e.CategoryId)
            .MustBeCategoryOfType(categoryRepository, CategoryType.Incomes)
            .When(e => e.CategoryId.HasValue);

        RuleFor(e => e.PaymentDate)
            .LessThanOrEqualTo(_ => provider.UtcNow)
            .WithError(ValidationErrors.General.PaymentDateInFuture)
            .When(e => e.PaymentDate.HasValue);
    }
}
