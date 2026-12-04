using Deed.Domain.Entities;
using Deed.Domain.Results;

namespace Deed.Application.BankNotifications.Import;

public interface IBankTransferImporter
{
    Task<Result> ImportAsync(
        BankConnection connection,
        BankNotification notification,
        int otherCapitalId,
        decimal? otherAmount,
        CancellationToken cancellationToken);
}
