using Deed.Api.Extensions;
using Deed.Application.Capitals.Queries.GetReferences;
using MediatR;

namespace Deed.Api.Endpoints.Capitals;

internal sealed class GetReferences : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("api/capitals/{id:int}/references", async (int id, ISender sender, CancellationToken ct) =>
            (await sender
                .Send(new GetCapitalReferencesQuery(id), ct))
                .Process())
            .AllowAnonymous()
            .WithTags(nameof(Capitals));
    }
}
