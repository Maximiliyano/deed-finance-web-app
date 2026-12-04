using Deed.Api.Extensions;
using Deed.Application.BankRules.Commands.LockCategory;
using Deed.Application.BankRules.Requests;
using MediatR;

namespace Deed.Api.Endpoints.BankRules;

internal sealed class LockCategory : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("api/bank-rules/category", async (LockBankRecordCategoryRequest request, ISender sender, CancellationToken ct) =>
            (await sender.Send(new LockBankRecordCategoryCommand(request.ExpenseId, request.IncomeId, request.CategoryId, request.Text, request.ConvertPast), ct))
                .Process())
            .RequireAuthorization()
            .RequireRateLimiting(RateLimitPolicies.Bank)
            .WithTags(nameof(BankRules));
    }
}
