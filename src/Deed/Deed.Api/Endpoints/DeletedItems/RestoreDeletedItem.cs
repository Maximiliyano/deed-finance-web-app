using Deed.Api.Extensions;
using Deed.Application.DeletedItems;
using Deed.Application.DeletedItems.Commands.Restore;
using MediatR;

namespace Deed.Api.Endpoints.DeletedItems;

internal sealed class RestoreDeletedItem : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("api/deleted-items/{kind}/{id:int}/restore", async (DeletedItemKind kind, int id, ISender sender, CancellationToken ct) =>
            (await sender.Send(new RestoreDeletedItemCommand(kind, id), ct)).Process())
            .RequireAuthorization()
            .WithTags(nameof(DeletedItems));
    }
}
