using Deed.Api.Extensions;
using Deed.Application.BankConnections.Commands.GenerateBankConnectionCapital;
using MediatR;

namespace Deed.Api.Endpoints.BankConnections;

internal sealed class GenerateBankConnectionCapital : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("api/bank-connections/{id:int}/capital", async (int id, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GenerateBankConnectionCapitalCommand(id), ct)).Process())
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicies.Bank)
            .WithTags(nameof(BankConnections));
    }
}
