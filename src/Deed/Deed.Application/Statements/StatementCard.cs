namespace Deed.Application.Statements;

internal sealed record StatementCard(
    string Card,
    string? Currency,
    decimal? ClosingBalance,
    IReadOnlyList<int> RowIndexes);
