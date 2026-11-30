using Deed.Api.Extensions;
using Deed.Application.TransferRequests.Queries.GetAll;
using MediatR;

namespace Deed.Api.Endpoints.TransferRequests;

internal sealed class GetRequests : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("api/transfer-requests", async (ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetTransferRequestsQuery(), ct)).Process())
            .RequireAuthorization()
            .WithTags(nameof(TransferRequests));
    }
}
