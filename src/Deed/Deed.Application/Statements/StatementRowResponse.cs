namespace Deed.Application.Statements;

public sealed record StatementRowResponse(
    string Id,
    DateTimeOffset Date,
    string Description,
    string? Category,
    decimal Amount,
    string? Currency,
    decimal? OriginalAmount,
    string? OriginalCurrency,
    decimal? Balance,
    string Status);
