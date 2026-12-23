namespace Deed.Application.Transfers.Requests;

public sealed record CreateTransferRequest(
    int SourceCapitalId,
    int DestinationCapitalId,
    decimal Amount,
    decimal DestinationAmount);
