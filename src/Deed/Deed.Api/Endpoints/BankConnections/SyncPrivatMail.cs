using Deed.Api.Extensions;
using Deed.Application.BankConnections.Commands.SyncPrivatMail;
using MediatR;

namespace Deed.Api.Endpoints.BankConnections;

internal sealed class SyncPrivatMail : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("api/bank-connections/mail/sync", async (ISender sender, CancellationToken ct) =>
            (await sender.Send(new SyncPrivatMailCommand(), ct)).Process())
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicies.Bank)
            .WithTags(nameof(BankConnections));
    }
}
