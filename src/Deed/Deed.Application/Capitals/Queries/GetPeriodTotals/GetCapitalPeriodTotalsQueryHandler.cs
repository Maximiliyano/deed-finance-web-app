using Deed.Application.Abstractions;
using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.Capitals.Responses;
using Deed.Application.Capitals.Specifications;
using Deed.Domain.Repositories;
using Deed.Domain.Results;

namespace Deed.Application.Capitals.Queries.GetPeriodTotals;

internal sealed class GetCapitalPeriodTotalsQueryHandler(
    IUser user,
    ICapitalRepository repository) : IQueryHandler<GetCapitalPeriodTotalsQuery, IEnumerable<CapitalPeriodTotalsResponse>>
{
    public async Task<Result<IEnumerable<CapitalPeriodTotalsResponse>>> Handle(
        GetCapitalPeriodTotalsQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(user.Id);

        var totals = await repository
            .GetPeriodTotalsAsync(
                new CapitalsByQueryParamsSpecification(user.Id),
                ToUtc(query.PeriodStart),
                ToUtc(query.PeriodEnd),
                cancellationToken)
            .ConfigureAwait(false);

        return Result.Success(totals.Select(t => new CapitalPeriodTotalsResponse(t.CapitalId, t.Income, t.Expense, t.TransferIn, t.TransferOut)));
    }

    private static DateTimeOffset? ToUtc(DateTime? value) =>
        value?.ToUtcOffset();
}
