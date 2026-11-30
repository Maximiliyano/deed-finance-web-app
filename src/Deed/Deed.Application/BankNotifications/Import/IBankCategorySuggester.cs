using Deed.Domain.Entities;

namespace Deed.Application.BankNotifications.Import;

public interface IBankCategorySuggester
{
    Task<BankCategorySuggestion?> SuggestAsync(BankNotification notification, CancellationToken cancellationToken);

    Task<BankCategorySuggestion?> FallbackAsync(BankNotification notification, CancellationToken cancellationToken);
}
