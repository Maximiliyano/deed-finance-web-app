using Deed.Domain.Entities;

namespace Deed.Application.BankNotifications.Import;

public interface IBankHistoryCapitalImporter
{
    Task<BankHistoryImportResult> ImportAsync(BankConnection connection, DateTimeOffset? from, bool includePending, CancellationToken cancellationToken);
}

public sealed record BankHistoryImportResult(int Imported, int Transfers, int Skipped)
{
    public static BankHistoryImportResult Empty { get; } = new(0, 0, 0);
}
