using MediatR;

namespace Deed.Api.Endpoints.TransferRequests;

internal sealed record CreateTransferRequestBody(
    string RecipientUserId,
    int SourceCapitalId,
    decimal Amount,
    string? Note);
