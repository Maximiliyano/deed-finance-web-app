using System.Globalization;
using System.Linq.Expressions;
using Deed.Application.Abstractions;
using Deed.Domain.Constants;
using Deed.Domain.Entities;

namespace Deed.Application.Capitals.Specifications;

internal sealed class CapitalsByQueryParamsSpecification : BaseSpecification<Capital>
{
    public CapitalsByQueryParamsSpecification(
        string? createdBy,
        string? searchTerm = null,
        string? sortBy = null,
        string? sortDirection = null,
        string? filterBy = null)
        : base(GetCriteria(createdBy, filterBy, searchTerm))
    {
        var keySelector = GetSortProperties(sortBy);

        switch (sortDirection?.ToLower(CultureInfo.CurrentCulture))
        {
            case "asc":
                ApplyOrderBy(keySelector);
                break;
            default:
                ApplyOrderByDescending(keySelector);
                break;
        }
    }

    private static Expression<Func<Capital, bool>>? GetCriteria(
        string? createdBy,
        string? filterBy,
        string? searchTerm)
    {
        Expression<Func<Capital, bool>>? userFilter = !string.IsNullOrEmpty(createdBy)
            ? c => c.CreatedBy == createdBy
            : null;

        var upperTerm = searchTerm?.ToUpperInvariant() ?? string.Empty;

#pragma warning disable CA1304, CA1311, CA1862
        Expression<Func<Capital, bool>>? additionalFilter = !string.IsNullOrWhiteSpace(searchTerm)
            ? c => c.Name.ToUpper().Contains(upperTerm)
            : filterBy switch
            {
                FilterKeysConstants.OnlyForSavings => c => !c.OnlyForSavings,
                _ => null
            };
#pragma warning restore CA1304, CA1311, CA1862

#pragma warning disable CA1508
        return userFilter is not null && additionalFilter is not null
            ? ExpressionExtension.Combine(userFilter, additionalFilter)
            : userFilter ?? additionalFilter;
#pragma warning restore CA1508
    }

    private static Expression<Func<Capital, object>> GetSortProperties(string? sortBy)
    {
        return sortBy switch
        {
            SortKeysConstants.Name => c => c.Name,
            SortKeysConstants.Balance => c => c.Balance,
            _ => c => c.OrderIndex
        };
    }
}
