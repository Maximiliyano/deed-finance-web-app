namespace Deed.Application.Statements;

public sealed record StatementRow(DateTimeOffset Date, string Description, decimal Amount, string? Currency, decimal? Balance);
