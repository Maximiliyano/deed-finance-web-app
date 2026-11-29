using Deed.Api.Extensions;
using Deed.Application.Goals.Commands.Fund;
using Deed.Domain.Results;
using MediatR;

namespace Deed.Api.Endpoints.Goals;

internal sealed class Fund : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("api/goals/{id:int}/funds", async (int id, FundGoalRequest request, ISender sender, CancellationToken ct) =>
            (await sender.Send(new FundGoalCommand(id, request.CapitalId, request.Amount, request.GoalAmount), ct))
                .Process(ResultType.NoContent))
            .AllowAnonymous()
            .WithTags(nameof(Goals));
    }
}

internal sealed record FundGoalRequest(
    int CapitalId,
    decimal Amount,
    decimal GoalAmount);
