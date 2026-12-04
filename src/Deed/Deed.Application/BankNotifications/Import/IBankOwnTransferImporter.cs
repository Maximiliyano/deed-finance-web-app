using Deed.Domain.Entities;
using Deed.Domain.Results;

namespace Deed.Application.BankNotifications.Import;

internal interface IBankOwnTransferImporter
{
    Task<Result?> TryAsync(
        BankConnection connection,
        BankNotification notification,
        BankContactIdentifier? ownIdentifier,
        CancellationToken cancellationToken);
}
