namespace Deed.Application.TransferRequests.Responses;

public sealed record TransferRequestResponse(
    int Id,
    string? Counterparty,
    decimal Amount,
    string Currency,
    string? Note,
    int? SourceCapitalId,
    DateTimeOffset CreatedAt);

public sealed record TransferRequestsResponse(
    IReadOnlyList<TransferRequestResponse> Incoming,
    IReadOnlyList<TransferRequestResponse> Outgoing);
