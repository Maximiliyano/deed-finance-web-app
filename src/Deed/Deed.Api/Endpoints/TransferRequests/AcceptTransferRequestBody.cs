using MediatR;

namespace Deed.Api.Endpoints.TransferRequests;

internal sealed record AcceptTransferRequestBody(int CapitalId);
