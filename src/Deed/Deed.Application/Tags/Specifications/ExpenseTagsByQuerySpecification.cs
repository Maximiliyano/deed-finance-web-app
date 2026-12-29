using Deed.Application.Abstractions;
using Deed.Domain.Entities;

namespace Deed.Application.Tags.Specifications;

internal sealed class ExpenseTagsByQuerySpecification
    : BaseSpecification<ExpenseTag>
{
#pragma warning disable CA1304, CA1311, CA1862
    public ExpenseTagsByQuerySpecification(
        string? term,
        string createdBy)
        : base(et => et.Expense.CreatedBy == createdBy
                     && (string.IsNullOrEmpty(term) || et.Tag.Name.ToUpper().Contains(Upper(term))))
#pragma warning restore CA1304, CA1311, CA1862
    {
        AddInclude(et => et.Tag);
    }

    private static string Upper(string? value)
        => value?.ToUpperInvariant() ?? string.Empty;
}
