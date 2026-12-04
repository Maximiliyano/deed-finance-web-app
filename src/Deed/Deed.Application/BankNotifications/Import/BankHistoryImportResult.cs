
namespace Deed.Application.BankNotifications.Import;

public sealed record BankHistoryImportResult(
    int Imported,
    int Skipped)
{
    public static BankHistoryImportResult Empty { get; } = new(0, 0);
}
