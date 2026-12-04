namespace Deed.Application.Statements;

public sealed record StatementRow(
    DateTimeOffset Date,
    string Card,
    string Description,
    decimal Amount,
    string? Currency,
    decimal? Balance,
    string? Category = null,
    decimal? OriginalAmount = null,
    string? OriginalCurrency = null);
