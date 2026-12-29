using Deed.Api.Extensions;
using Deed.Application.Incomes.Commands.ConvertToTransfer;
using Deed.Application.Transfers.Requests;
using MediatR;

namespace Deed.Api.Endpoints.Incomes;

internal sealed class ConvertToTransfer : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("api/incomes/{id:int}/as-transfer", async (int id, ConvertToTransferRequest request, ISender sender, CancellationToken ct) =>
            (await sender
                .Send(new ConvertIncomeToTransferCommand(id, request.CapitalId, request.OtherAmount, request.KeepBalances), ct))
                .Process())
            .AllowAnonymous()
            .WithTags(nameof(Incomes));
    }
}
