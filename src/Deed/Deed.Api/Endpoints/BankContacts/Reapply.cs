using Deed.Api.Extensions;
using Deed.Application.BankContacts.Commands.Reapply;
using MediatR;

namespace Deed.Api.Endpoints.BankContacts;

internal sealed class Reapply : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("api/bank-contacts/reapply", async (bool? dryRun, ISender sender, CancellationToken ct) =>
            (await sender.Send(new ReapplyBankContactsCommand(dryRun ?? true), ct)).Process())
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicies.Bank)
            .WithTags(nameof(BankContacts));
    }
}
