using Deed.Api.Extensions;
using Deed.Application.TransferRequests.Commands.Close;
using Deed.Domain.Results;
using MediatR;

namespace Deed.Api.Endpoints.TransferRequests;

internal sealed class CancelRequest : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("api/transfer-requests/{id:int}/cancel", async (int id, ISender sender, CancellationToken ct) =>
            (await sender.Send(new CloseTransferRequestCommand(id, ByRecipient: false), ct))
                .Process(ResultType.NoContent))
            .RequireAuthorization()
            .WithTags(nameof(TransferRequests));
    }
}
