using Deed.Domain.Entities;
using Deed.Domain.Results;

namespace Deed.Application.BankNotifications.Import;

public interface IBankDebtImporter
{
    Task<Result> ImportAsync(
        BankConnection connection,
        BankNotification notification,
        CancellationToken cancellationToken);

    Task<Result> ImportForContactAsync(
        BankConnection connection,
        BankNotification notification,
        BankContact contact,
        CancellationToken cancellationToken);
}
