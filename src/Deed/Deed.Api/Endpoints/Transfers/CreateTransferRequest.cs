using MediatR;

namespace Deed.Api.Endpoints.Transfers;

internal sealed record CreateTransferRequest(
    int SourceCapitalId,
    int DestinationCapitalId,
    decimal Amount,
    decimal DestinationAmount);
