namespace Deed.Application.TransferRequests.Requests;

public sealed record CreateTransferRequestBody(
    string RecipientUserId,
    int SourceCapitalId,
    decimal Amount,
    string? Note);
