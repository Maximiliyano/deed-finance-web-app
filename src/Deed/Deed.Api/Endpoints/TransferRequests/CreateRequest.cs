using Deed.Api.Extensions;
using Deed.Application.TransferRequests.Commands.Create;
using MediatR;

namespace Deed.Api.Endpoints.TransferRequests;

internal sealed class CreateRequest : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("api/transfer-requests", async (CreateTransferRequestBody body, ISender sender, CancellationToken ct) =>
            (await sender.Send(new CreateTransferRequestCommand(body.RecipientUserId, body.SourceCapitalId, body.Amount, body.Note), ct))
                .Process())
            .RequireAuthorization()
            .WithTags(nameof(TransferRequests));
    }
}

internal sealed record CreateTransferRequestBody(
    string RecipientUserId,
    int SourceCapitalId,
    decimal Amount,
    string? Note);
