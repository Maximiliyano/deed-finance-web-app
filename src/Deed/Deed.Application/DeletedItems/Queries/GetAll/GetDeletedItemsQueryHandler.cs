using Deed.Application.Abstractions.Messaging;
using Deed.Application.Abstractions.Settings;
using Deed.Application.Auth;
using Deed.Application.DeletedItems.Responses;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Microsoft.Extensions.Options;

namespace Deed.Application.DeletedItems.Queries.GetAll;

internal sealed class GetDeletedItemsQueryHandler(
    IDeletedItemRepository repository,
    IDateTimeProvider dateTimeProvider,
    IOptions<SoftDeleteSettings> options,
    IUser user)
    : IQueryHandler<GetDeletedItemsQuery, DeletedItemsResponse>
{
    public async Task<Result<DeletedItemsResponse>> Handle(
        GetDeletedItemsQuery query,
        CancellationToken cancellationToken)
    {
        var months = options.Value.RetentionMonths;
        var since = dateTimeProvider.UtcNow.AddMonths(-months);

        var records = await repository
            .GetAsync(user.Id, since, options.Value.MaxItemsPerKind, cancellationToken)
            .ConfigureAwait(false);

        var items = records.Capitals.Select(x => x.ToDeletedItem(months))
            .Concat(records.Expenses.Select(x => x.ToDeletedItem(months)))
            .Concat(records.Incomes.Select(x => x.ToDeletedItem(months)))
            .Concat(records.Transfers.Select(x => x.ToDeletedItem(months)))
            .Concat(records.Goals.Select(x => x.ToDeletedItem(months)))
            .Concat(records.Debts.Select(x => x.ToDeletedItem(months)))
            .Concat(records.BudgetEstimations.Select(x => x.ToDeletedItem(months)))
            .Concat(records.UtilityBills.Select(x => x.ToDeletedItem(months)))
            .OrderByDescending(item => item.DeletedAt)
            .ToList();

        return Result.Success(new DeletedItemsResponse(months, items));
    }
}
