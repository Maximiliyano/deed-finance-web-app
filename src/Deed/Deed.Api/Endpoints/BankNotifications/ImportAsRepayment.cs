using Deed.Api.Extensions;
using Deed.Application.BankNotifications.Commands.ImportAsRepayment;
using Deed.Application.BankNotifications.Requests;
using Deed.Domain.Results;
using MediatR;

namespace Deed.Api.Endpoints.BankNotifications;

internal sealed class ImportAsRepayment : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("api/bank-notifications/{id:int}/as-repayment", async (int id, ImportBankNotificationAsRepaymentRequest request, ISender sender, CancellationToken ct) =>
            (await sender.Send(new ImportBankNotificationAsRepaymentCommand(id, request.DebtId), ct))
                .Process(ResultType.NoContent))
            .RequireAuthorization()
            .WithTags(nameof(BankNotifications));
    }
}
