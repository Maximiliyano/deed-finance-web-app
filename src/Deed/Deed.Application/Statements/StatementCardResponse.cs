namespace Deed.Application.Statements;

public sealed record StatementCardResponse(
    string Card,
    string? Currency,
    decimal? ClosingBalance,
    int? CapitalId,
    string? CapitalName,
    bool CapitalCreated,
    decimal? CapitalBalance,
    int Imported,
    decimal BalanceChange,
    IReadOnlyList<StatementRowResponse> Rows);
