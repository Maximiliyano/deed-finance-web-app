namespace Deed.Application.BankConnections.Responses;

public sealed record BankCapitalGenerationResponse(int CapitalId, int Imported, int Transfers);
