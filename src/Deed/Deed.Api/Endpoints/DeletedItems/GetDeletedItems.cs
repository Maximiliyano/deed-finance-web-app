using Deed.Api.Extensions;
using Deed.Application.DeletedItems.Queries.GetAll;
using MediatR;

namespace Deed.Api.Endpoints.DeletedItems;

internal sealed class GetDeletedItems : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("api/deleted-items", async (ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetDeletedItemsQuery(), ct)).Process())
            .RequireAuthorization()
            .WithTags(nameof(DeletedItems));
    }
}
