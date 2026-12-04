using Deed.Api.Extensions;
using Deed.Application.Capitals.Queries.GetPeriodTotals;
using MediatR;

namespace Deed.Api.Endpoints.Capitals;

internal sealed class GetPeriodTotals : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("api/capitals/period-totals", async (DateTime? periodStart, DateTime? periodEnd, ISender sender, CancellationToken ct) =>
            (await sender
                .Send(new GetCapitalPeriodTotalsQuery(periodStart, periodEnd), ct))
                .Process())
            .AllowAnonymous()
            .WithTags(nameof(Capitals));
    }
}
