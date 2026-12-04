using Deed.Application.BankNotifications.Import;
using Deed.Domain.Entities;

namespace Deed.Application.BankNotifications.Ai;

public interface IAiCategorySuggestion
{
    Task<BankCategorySuggestion?> SuggestAsync(
        BankNotification notification,
        CancellationToken cancellationToken);
}
