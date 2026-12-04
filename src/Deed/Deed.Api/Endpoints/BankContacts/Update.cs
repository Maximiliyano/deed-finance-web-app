using Deed.Api.Extensions;
using Deed.Application.BankContacts.Commands.Update;
using Deed.Application.BankContacts.Requests;
using Deed.Domain.Results;
using MediatR;

namespace Deed.Api.Endpoints.BankContacts;

internal sealed class Update : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("api/bank-contacts/{id:int}", async (int id, BankContactRequest request, ISender sender, CancellationToken ct) =>
            (await sender.Send(new UpdateBankContactCommand(id, request.Name, request.Kind, request.Identifiers), ct))
                .Process(ResultType.NoContent))
            .RequireAuthorization()
            .WithTags(nameof(BankContacts));
    }
}
