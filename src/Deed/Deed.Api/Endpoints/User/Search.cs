using Deed.Api.Extensions;
using Deed.Application.Users.Queries.Search;
using MediatR;

namespace Deed.Api.Endpoints.User;

internal sealed class Search : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("api/users/search", async (string? term, ISender sender, CancellationToken ct) =>
            (await sender.Send(new SearchUsersQuery(term ?? string.Empty), ct)).Process())
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicies.Search)
            .WithTags(nameof(User));
    }
}
