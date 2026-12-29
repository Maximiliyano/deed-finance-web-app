using Deed.Api.Extensions;
using Deed.Application.Dashboard.Queries.GetMonthly;
using MediatR;

namespace Deed.Api.Endpoints.Dashboard;

internal sealed class GetMonthly : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("api/dashboard/monthly", async (DateTime periodStart, DateTime periodEnd, string? currency, int[]? capitalIds, ISender sender, CancellationToken ct) =>
            (await sender
                .Send(new GetDashboardMonthlyQuery(periodStart, periodEnd, currency, capitalIds), ct))
                .Process())
            .AllowAnonymous()
            .WithTags(nameof(Dashboard));
    }
}
