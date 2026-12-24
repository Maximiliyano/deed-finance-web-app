using Deed.Application.Abstractions;
using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.BankNotifications;
using Deed.Application.Expenses.Responses;
using Deed.Application.Expenses.Specifications;
using Deed.Domain.Repositories;
using Deed.Domain.Results;

namespace Deed.Application.Expenses.Queries.GetAll;

internal sealed class GetExpensesByCategoryHandler(
    IUser user,
    IExpenseRepository repository,
    BankRowInfoLoader bankRows)
    : IQueryHandler<GetExpensesByCategoryQuery, IEnumerable<CategoryExpenseResponse>>
{
    public async Task<Result<IEnumerable<CategoryExpenseResponse>>> Handle(
        GetExpensesByCategoryQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNullOrEmpty(user.Id);
        var expenses = await repository.GetAllAsync(new ExpenseByQueriesSpecification(user.Id, query.CapitalId, query.PeriodStart?.ToUtcOffset(), query.PeriodEnd?.ToUtcOffset()), cancellationToken).ConfigureAwait(false);

        if (!expenses.Any())
        {
            return Result.Success(Enumerable.Empty<CategoryExpenseResponse>());
        }

        var bank = await bankRows.LoadAsync(expenses.Select(e => e.BankExternalId), cancellationToken).ConfigureAwait(false);

        var totalSum = expenses.Sum(e => e.Amount);

        const decimal Epsilon = 0.0001m;

        var grouped = expenses
            .GroupBy(e => e.CategoryId)
            .Select(g =>
            {
                var categorySum = g.Sum(e => e.Amount);
                var category = g.First().Category;

                var percentage = Math.Abs(totalSum) < Epsilon
                    ? 0m
                    : Math.Round(categorySum / totalSum * 100, 2);

                return new CategoryExpenseResponse(
                    g.Key,
                    category?.Name ?? "Undefined",
                    categorySum,
                    percentage,
                    category?.MonthlyLimit ?? 0m,
                    category?.Icon,
                    category?.Color,
                    g.ToResponses(bank)
                );

            });

        return Result.Success(grouped);
    }
}
