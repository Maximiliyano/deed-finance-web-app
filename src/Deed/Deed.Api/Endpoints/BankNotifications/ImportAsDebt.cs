using Deed.Api.Extensions;
using Deed.Application.BankNotifications.Commands.ImportAsDebt;
using Deed.Application.BankNotifications.Requests;
using MediatR;

namespace Deed.Api.Endpoints.BankNotifications;

internal sealed class ImportAsDebt : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("api/bank-notifications/{id:int}/as-debt", async (int id, ImportBankNotificationAsDebtRequest request, ISender sender, CancellationToken ct) =>
            (await sender.Send(new ImportBankNotificationAsDebtCommand(id, request.RememberRule, request.ConvertPast), ct))
                .Process())
            .RequireAuthorization()
            .WithTags(nameof(BankNotifications));
    }
}
