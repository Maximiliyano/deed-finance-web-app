using Deed.Domain.Entities;

namespace Deed.Application.BankNotifications.Import;

public interface IBankHistoryCapitalImporter
{
    Task<BankHistoryImportResult> ImportAsync(
        BankConnection connection,
        DateTimeOffset? from,
        bool includePending,
        CancellationToken cancellationToken);
}
