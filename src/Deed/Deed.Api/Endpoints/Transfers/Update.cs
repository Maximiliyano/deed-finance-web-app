using Deed.Api.Extensions;
using Deed.Application.Transfers.Commands.Update;
using Deed.Domain.Results;
using MediatR;

namespace Deed.Api.Endpoints.Transfers;

internal sealed class Update : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("api/transfers/{id:int}", async (int id, UpdateTransferRequest request, ISender sender, CancellationToken ct) =>
            (await sender.Send(new UpdateTransferCommand(
                id,
                request.SourceCapitalId,
                request.DestinationCapitalId,
                request.Amount,
                request.DestinationAmount), ct))
                .Process(ResultType.NoContent))
            .AllowAnonymous()
            .WithTags(nameof(Transfers));
    }
}

internal sealed record UpdateTransferRequest(
    int SourceCapitalId,
    int DestinationCapitalId,
    decimal Amount,
    decimal DestinationAmount);
