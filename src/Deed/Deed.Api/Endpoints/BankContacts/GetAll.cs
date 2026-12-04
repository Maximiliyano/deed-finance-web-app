using Deed.Api.Extensions;
using Deed.Application.BankContacts.Queries.GetAll;
using MediatR;

namespace Deed.Api.Endpoints.BankContacts;

internal sealed class GetAll : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("api/bank-contacts", async (ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetBankContactsQuery(), ct)).Process())
            .RequireAuthorization()
            .WithTags(nameof(BankContacts));
    }
}
