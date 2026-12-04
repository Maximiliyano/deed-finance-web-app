namespace Deed.Application.TransferRequests.Responses;

public sealed record TransferRequestsResponse(
    IReadOnlyList<TransferRequestResponse> Incoming,
    IReadOnlyList<TransferRequestResponse> Outgoing);
