using Deed.Api.Extensions;
using Deed.Application.BudgetEstimations.Commands.RecalculateCurrency;
using Deed.Application.BudgetEstimations.Requests;
using MediatR;

namespace Deed.Api.Endpoints.BudgetEstimations;

internal sealed class RecalculateCurrency : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("api/budget-estimations/recalculate-currency", async (RecalculateBudgetEstimationCurrencyRequest request, ISender sender, CancellationToken ct) =>
            (await sender
                .Send(new RecalculateBudgetEstimationCurrencyCommand(request.CapitalId), ct))
                .Process())
            .AllowAnonymous()
            .WithTags(nameof(BudgetEstimations));
    }
}
