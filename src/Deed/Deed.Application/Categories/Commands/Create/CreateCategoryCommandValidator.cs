using Deed.Application.Categories.Specifications;
using Deed.Application.Abstractions;
using Deed.Domain.Constants;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using FluentValidation;

namespace Deed.Application.Categories.Commands.Create;

internal sealed class CreateCategoryCommandValidator : AbstractValidator<CreateCategoryCommand>
{
    public CreateCategoryCommandValidator(ICategoryRepository repository)
    {
        RuleFor(c => c.Name)
            .NotEmpty()
            .WithError(ValidationErrors.Category.EmptyName)
            .MaximumLength(ValidationConstants.MaxLengthName)
            .WithError(ValidationErrors.Category.NameTooLong)
            .MustAsync(async (command, name, ct) =>
                !await repository.AnyAsync(new CategoryByNameSpecification(name, command.Type), ct).ConfigureAwait(false))
            .WithError(ValidationErrors.Category.AlreadyExists);

        RuleFor(c => c.Type)
            .Must(type => type is not CategoryType.None)
            .WithError(ValidationErrors.Category.InvalidType);

        RuleFor(c => c.Icon)
            .MustBeCategoryIcon();

        RuleFor(c => c.Color)
            .MustBeCategoryColor();

        RuleFor(c => c.MonthlyLimit)
            .GreaterThanOrEqualTo(ValidationConstants.ZeroValue)
            .WithError(DomainErrors.Category.MonthlyLimitGreaterEqualZero);
    }
};
