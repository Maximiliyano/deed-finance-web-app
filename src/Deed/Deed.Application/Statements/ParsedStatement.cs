namespace Deed.Application.Statements;

public sealed record ParsedStatement(
    IReadOnlyList<StatementRow> Rows,
    IReadOnlyList<string> Warnings);
