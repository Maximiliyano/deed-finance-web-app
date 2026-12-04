using Deed.Application.Categories.Response;
using Deed.Domain.Entities;
using Deed.Domain.Enums;

namespace Deed.Application.BankNotifications.Import;

public interface IBankCategorySuggester
{
    Task<BankCategorySuggestion?> SuggestAsync(
        BankNotification notification,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<CategoryResponse>> CategoriesAsync(
        BankTransactionDirection direction,
        CancellationToken cancellationToken);

    Task<BankCategorySuggestion?> FallbackAsync(
        BankNotification notification,
        CancellationToken cancellationToken);
}
