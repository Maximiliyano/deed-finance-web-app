using System.Diagnostics.CodeAnalysis;
using Deed.Domain.Entities;
using Deed.Domain.Errors;
using Deed.Domain.Results;

namespace Deed.Application.DeletedItems;

internal static class DeletedItemRules
{
    public static Error? BlockedBy(Expense expense)
        => CapitalBlock(expense.Capital) ?? CategoryBlock(expense.Category);

    public static Error? BlockedBy(Income income)
        => CapitalBlock(income.Capital) ?? CategoryBlock(income.Category);

    public static Error? BlockedBy(UtilityBill bill)
        => CapitalBlock(bill.Capital) ?? CategoryBlock(bill.Category);

    public static Error? BlockedBy(Transfer transfer)
        => CapitalBlock(transfer.SourceCapital) ?? CapitalBlock(transfer.DestinationCapital);

    public static Error? CategoryBlock(Category? category)
        => category is { IsDeleted: true } ? DomainErrors.DeletedItem.CategoryDeleted(category.Name) : null;

    public static bool IsRestorable<TEntity>(
        [NotNullWhen(true)] TEntity? entity,
        DateTimeOffset since)
        where TEntity : class, ISoftDeletableEntity
        => entity is { IsDeleted: true, DeletedAt: { } deletedAt } && deletedAt >= since;

    private static Error? CapitalBlock(Capital? capital)
        => capital switch
        {
            null => DomainErrors.DeletedItem.NotFound,
            { IsDeleted: true } => DomainErrors.DeletedItem.CapitalDeleted(capital.Name),
            { IsManaged: true } => DomainErrors.Capital.Managed,
            _ => null
        };
}
