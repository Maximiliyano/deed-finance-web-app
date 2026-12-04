using Deed.Api.Extensions;
using Deed.Application.BankNotifications.Commands.ImportAsTransfer;
using Deed.Application.BankNotifications.Requests;
using MediatR;

namespace Deed.Api.Endpoints.BankNotifications;

internal sealed class ImportAsTransfer : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("api/bank-notifications/{id:int}/as-transfer", async (int id, ImportBankNotificationAsTransferRequest request, ISender sender, CancellationToken ct) =>
            (await sender.Send(new ImportBankNotificationAsTransferCommand(id, request.CapitalId, request.Amount, request.RememberRule, request.ConvertPast), ct))
                .Process())
            .RequireAuthorization()
            .WithTags(nameof(BankNotifications));
    }
}
