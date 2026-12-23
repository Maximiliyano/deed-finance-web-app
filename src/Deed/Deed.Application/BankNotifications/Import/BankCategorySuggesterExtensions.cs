using Deed.Domain.Entities;
using Deed.Domain.Enums;

namespace Deed.Application.BankNotifications.Import;

internal static class BankCategorySuggesterExtensions
{
    internal static async Task<int?> ResolveAsync(
        this IBankCategorySuggester suggester,
        BankConnection connection,
        BankNotification notification,
        CancellationToken cancellationToken)
        => (await suggester.SuggestAsync(notification, cancellationToken).ConfigureAwait(false))?.Id
            ?? (notification.Direction == BankTransactionDirection.Outgoing ? connection.ExpenseCategoryId : connection.IncomeCategoryId)
            ?? (await suggester.FallbackAsync(notification, cancellationToken).ConfigureAwait(false))?.Id;

    internal static async Task<BankCategorySuggestion?> ResolveConceptAsync(
        this IBankCategorySuggester suggester,
        BankTransactionDirection direction,
        BankCategoryConcept concept,
        CancellationToken cancellationToken)
    {
        var categories = await suggester.CategoriesAsync(direction, cancellationToken).ConfigureAwait(false);

        return BankCategoryResolver.ResolveConcept(direction, categories, concept);
    }
}
