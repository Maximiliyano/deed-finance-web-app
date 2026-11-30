using Deed.Domain.Entities;

namespace Deed.Application.BankNotifications.Import;

public interface IBankHistoryCapitalImporter
{
    Task<BankHistoryImportResult> ImportAsync(BankConnection connection, DateTimeOffset? from, bool includePending, CancellationToken cancellationToken);

    Task<BankHistoryImportResult> RematchAsync(BankConnection connection, CancellationToken cancellationToken);
}

public sealed record BankHistoryImportResult(int Imported, int Transfers, int Skipped, int Linked = 0)
{
    public static BankHistoryImportResult Empty { get; } = new(0, 0, 0);
}
