
namespace Deed.Application.Statements.Commands.Import;

public sealed record StatementCardTarget(
    string Card,
    int? CapitalId,
    string? NewCapitalName,
    StatementBalanceMode BalanceMode);
