namespace Deed.Application.BankConnections.Requests;

public sealed record ConnectMonobankRequest(
    string Token,
    string AccountId,
    string? Iban,
    string? Label,
    string? Currency = null,
    bool GenerateCapital = false,
    decimal? Balance = null);
