using Deed.Api.Extensions;
using Deed.Application.BankRules.Commands.Delete;
using Deed.Domain.Results;
using MediatR;

namespace Deed.Api.Endpoints.BankRules;

internal sealed class Delete : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("api/bank-rules/{id:int}", async (int id, ISender sender, CancellationToken ct) =>
            (await sender.Send(new DeleteBankRuleCommand(id), ct)).Process(ResultType.NoContent))
            .RequireAuthorization()
            .WithTags(nameof(BankRules));
    }
}
