namespace Deed.Application.BankRules.Responses;

public sealed record BankRuleResponse(
    int Id,
    string Counterparty,
    string Direction,
    string Action,
    int? CapitalId,
    int? CategoryId);
