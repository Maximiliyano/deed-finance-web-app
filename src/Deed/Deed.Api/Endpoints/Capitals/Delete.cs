using Deed.Api.Extensions;
using Deed.Application.Capitals.Commands.Delete;
using Deed.Domain.Results;
using MediatR;

namespace Deed.Api.Endpoints.Capitals;

internal sealed class Delete : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("api/capitals/{id:int}", async (int id, bool? deleteReferences, ISender sender, CancellationToken ct) =>
            (await sender
                .Send(new DeleteCapitalCommand(id, deleteReferences ?? false), ct))
                .Process(ResultType.NoContent))
            .AllowAnonymous()
            .WithTags(nameof(Capitals));
    }
}
