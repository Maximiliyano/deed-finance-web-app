using Deed.Api.Extensions;
using Deed.Application.BankContacts.Commands.Delete;
using Deed.Domain.Results;
using MediatR;

namespace Deed.Api.Endpoints.BankContacts;

internal sealed class Delete : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("api/bank-contacts/{id:int}", async (int id, ISender sender, CancellationToken ct) =>
            (await sender.Send(new DeleteBankContactCommand(id), ct))
                .Process(ResultType.NoContent))
            .RequireAuthorization()
            .WithTags(nameof(BankContacts));
    }
}
