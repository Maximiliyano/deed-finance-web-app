namespace Deed.Application.BankConnections.Requests;

public sealed record ConnectBankAccountRequest(
    string? Label,
    bool GenerateCapital = false);
