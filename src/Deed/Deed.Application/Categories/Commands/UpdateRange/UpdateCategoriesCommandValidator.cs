using Deed.Application.Abstractions;
using Deed.Application.Categories.Requests;
using Deed.Application.Categories.Specifications;
using Deed.Domain.Constants;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using FluentValidation;

namespace Deed.Application.Categories.Commands.UpdateRange;

internal sealed class UpdateCategoriesCommandValidator : AbstractValidator<UpdateCategoriesCommand>
{
    public UpdateCategoriesCommandValidator(ICategoryRepository categoryRepository)
    {
        RuleFor(c => c.Requests)
            .Cascade(CascadeMode.Stop)
            .Must(requests => requests.Any())
            .WithError(DomainErrors.General.EmptyCollection);

        RuleForEach(c => c.Requests)
            .ChildRules(request =>
            {
                request.RuleFor(r => r.MonthlyLimit)
                    .GreaterThanOrEqualTo(ValidationConstants.ZeroValue)
                    .WithError(DomainErrors.Category.MonthlyLimitGreaterEqualZero);

                request.RuleFor(r => r.Icon)
                    .MustBeCategoryIcon();

                request.RuleFor(r => r.Color)
                    .MustBeCategoryColor();

                request.RuleFor(r => r.Name)
                    .NotEmpty()
                    .WithError(ValidationErrors.Category.EmptyName)
                    .MaximumLength(ValidationConstants.MaxLengthName)
                    .WithError(ValidationErrors.Category.NameTooLong);
            });

        RuleFor(c => c.Requests)
            .MustAsync((requests, ct) => NamesAreUniquePerTypeAsync(categoryRepository, requests, ct))
            .WithError(ValidationErrors.Category.AlreadyExists);
    }

    private static async Task<bool> NamesAreUniquePerTypeAsync(
        ICategoryRepository categoryRepository,
        IEnumerable<UpdateCategoryRequest> requests,
        CancellationToken cancellationToken)
    {
        var list = requests.ToList();

        if (list.Count == 0)
        {
            return true;
        }

        var stored = (await categoryRepository
            .GetAllAsync(new CategoriesByQuerySpecification([]), cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(c => c.Id);

        var final = stored.ToDictionary(pair => pair.Key, pair => (pair.Value.Name, pair.Value.Type));
        var changed = new List<int>();

        foreach (var request in list.Where(r => stored.ContainsKey(r.Id)))
        {
            var current = stored[request.Id];
            var name = request.Name ?? current.Name;
            var type = request.Type ?? current.Type;

            if (!string.Equals(name, current.Name, StringComparison.Ordinal) || type != current.Type)
            {
                changed.Add(request.Id);
            }

            final[request.Id] = (name, type);
        }

        return changed.All(id => !final.Any(other =>
            other.Key != id
            && other.Value.Type == final[id].Type
            && string.Equals(other.Value.Name, final[id].Name, StringComparison.OrdinalIgnoreCase)));
    }
}
