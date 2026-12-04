namespace Deed.Application.Statements;

public sealed record ParsedStatement(
    IReadOnlyList<StatementRow> Rows,
    decimal? ClosingBalance,
    string? AccountIban,
    IReadOnlyList<string> Warnings);
