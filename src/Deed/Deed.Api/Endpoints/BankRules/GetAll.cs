using Deed.Api.Extensions;
using Deed.Application.BankRules.Queries.GetAll;
using MediatR;

namespace Deed.Api.Endpoints.BankRules;

internal sealed class GetAll : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("api/bank-rules", async (ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetBankRulesQuery(), ct)).Process())
            .RequireAuthorization()
            .WithTags(nameof(BankRules));
    }
}
