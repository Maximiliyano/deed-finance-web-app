using Deed.Application.Categories;
using Deed.Application.Categories.Response;
using Deed.Application.Categories.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.Statements.Commands.Import;

internal sealed class CategoryLookup(
    ICategoryRepository repository,
    int? incomeDefault,
    int? expenseDefault)
{
    private readonly Dictionary<CategoryType, IReadOnlyList<CategoryResponse>> _byType = [];

    public async Task<Error?> ResolveAsync(
        ClassifiedRow item,
        CancellationToken cancellationToken)
    {
        var type = item.Row.Amount < 0 ? CategoryType.Expenses : CategoryType.Incomes;
        var all = await LoadAsync(type, cancellationToken).ConfigureAwait(false);
        var named = item.Row.Category is { } name
            ? all.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase))
            : null;

        if (named is not null)
        {
            item.CategoryId = named.Id;

            return null;
        }

        var fallback = type == CategoryType.Expenses ? expenseDefault : incomeDefault;

        if (fallback is null)
        {
            return DomainErrors.Bank.CategoryRequired;
        }

        var chosen = all.FirstOrDefault(c => c.Id == fallback);

        if (chosen is null)
        {
            var stored = await repository.GetAsync(new CategoryByIdSpecification(fallback.Value), cancellationToken).ConfigureAwait(false);

            return stored is null ? DomainErrors.General.NotFound("category") : DomainErrors.Bank.CategoryTypeMismatch;
        }

        item.CategoryId = chosen.Id;

        return null;
    }

    private async Task<IReadOnlyList<CategoryResponse>> LoadAsync(
        CategoryType type,
        CancellationToken cancellationToken)
    {
        if (!_byType.TryGetValue(type, out var list))
        {
            list = [.. (await repository
                .GetAllAsync(new CategoriesByQuerySpecification([], type: type, includeDeleted: false), cancellationToken)
                .ConfigureAwait(false)).ToResponses()];
            _byType[type] = list;
        }

        return list;
    }
}
