using Deed.Api.Extensions;
using Deed.Application.TransferRequests.Commands.Accept;
using Deed.Domain.Results;
using MediatR;

namespace Deed.Api.Endpoints.TransferRequests;

internal sealed class AcceptRequest : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("api/transfer-requests/{id:int}/accept", async (int id, AcceptTransferRequestBody body, ISender sender, CancellationToken ct) =>
            (await sender.Send(new AcceptTransferRequestCommand(id, body.CapitalId), ct))
                .Process(ResultType.NoContent))
            .RequireAuthorization()
            .WithTags(nameof(TransferRequests));
    }
}

internal sealed record AcceptTransferRequestBody(int CapitalId);
