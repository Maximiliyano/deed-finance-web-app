using Deed.Api.Extensions;
using Deed.Application.BankContacts.Commands.Create;
using Deed.Application.BankContacts.Requests;
using MediatR;

namespace Deed.Api.Endpoints.BankContacts;

internal sealed class Create : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("api/bank-contacts", async (BankContactRequest request, ISender sender, CancellationToken ct) =>
            (await sender.Send(new CreateBankContactCommand(request.Name, request.Kind, request.IsOwn, request.Identifiers), ct))
                .Process())
            .RequireAuthorization()
            .WithTags(nameof(BankContacts));
    }
}
