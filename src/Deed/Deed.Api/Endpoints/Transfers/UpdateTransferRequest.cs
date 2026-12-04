using MediatR;

namespace Deed.Api.Endpoints.Transfers;

internal sealed record UpdateTransferRequest(
    int SourceCapitalId,
    int DestinationCapitalId,
    decimal Amount,
    decimal DestinationAmount);
