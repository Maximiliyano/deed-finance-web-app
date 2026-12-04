using Deed.Api.Extensions;
using Deed.Application.BankNotifications.Commands.ImportAsCategory;
using Deed.Application.BankNotifications.Requests;
using MediatR;

namespace Deed.Api.Endpoints.BankNotifications;

internal sealed class ImportAsCategory : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("api/bank-notifications/{id:int}/as-category", async (int id, ImportBankNotificationAsCategoryRequest request, ISender sender, CancellationToken ct) =>
            (await sender.Send(new ImportBankNotificationAsCategoryCommand(id, request.CategoryId, request.RememberRule, request.ConvertPast, request.RuleText), ct))
                .Process())
            .RequireAuthorization()
            .WithTags(nameof(BankNotifications));
    }
}
