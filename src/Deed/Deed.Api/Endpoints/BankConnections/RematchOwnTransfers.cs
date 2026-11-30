using Deed.Api.Extensions;
using Deed.Application.BankConnections.Commands.RematchOwnTransfers;
using MediatR;

namespace Deed.Api.Endpoints.BankConnections;

internal sealed class RematchOwnTransfers : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("api/bank-connections/transfers/rematch", async (ISender sender, CancellationToken ct) =>
            (await sender.Send(new RematchOwnTransfersCommand(), ct)).Process())
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicies.Bank)
            .WithTags(nameof(BankConnections));
    }
}
