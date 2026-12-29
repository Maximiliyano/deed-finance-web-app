using Deed.Api.Extensions;
using Deed.Application.Expenses.Commands.ConvertToTransfer;
using Deed.Application.Transfers.Requests;
using MediatR;

namespace Deed.Api.Endpoints.Expenses;

internal sealed class ConvertToTransfer : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("api/expenses/{id:int}/as-transfer", async (int id, ConvertToTransferRequest request, ISender sender, CancellationToken ct) =>
            (await sender
                .Send(new ConvertExpenseToTransferCommand(id, request.CapitalId, request.OtherAmount, request.KeepBalances), ct))
                .Process())
            .AllowAnonymous()
            .WithTags(nameof(Expenses));
    }
}
