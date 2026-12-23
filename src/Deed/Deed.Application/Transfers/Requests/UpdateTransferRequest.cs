namespace Deed.Application.Transfers.Requests;

public sealed record UpdateTransferRequest(
    int SourceCapitalId,
    int DestinationCapitalId,
    decimal Amount,
    decimal DestinationAmount);
