namespace Deed.Application.Capitals.Responses;

public sealed record StatementImportResponse(
    bool DryRun,
    string Currency,
    string? AccountIban,
    decimal? ClosingBalance,
    decimal CurrentBalance,
    int Imported,
    decimal BalanceChange,
    IReadOnlyList<StatementRowResponse> Rows,
    IReadOnlyList<string> Warnings);

public sealed record StatementRowResponse(
    string Id,
    DateTimeOffset Date,
    string Description,
    decimal Amount,
    string Currency,
    decimal? Balance,
    string Status);
