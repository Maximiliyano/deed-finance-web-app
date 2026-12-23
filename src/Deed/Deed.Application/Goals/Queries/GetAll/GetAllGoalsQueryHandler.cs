using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.Exchanges;
using Deed.Application.Goals.Responses;
using Deed.Application.Goals.Specifications;
using Deed.Application.UserSettings;
using Deed.Domain.Repositories;
using Deed.Domain.Results;

namespace Deed.Application.Goals.Queries.GetAll;

internal sealed class GetAllGoalsQueryHandler(
    IGoalRepository repository,
    IUserSettingsRepository userSettingsRepository,
    IExchangeRateProvider exchangeRateProvider,
    IUser user)
    : IQueryHandler<GetAllGoalsQuery, IEnumerable<GoalResponse>>
{
    public async Task<Result<IEnumerable<GoalResponse>>> Handle(
        GetAllGoalsQuery query,
        CancellationToken cancellationToken)
    {
        var goals = await repository
            .GetAllAsync(new GoalsByUserSpecification(user.Id), cancellationToken)
            .ConfigureAwait(false);

        var currency = await userSettingsRepository.GetCurrencyAsync(user.Id, cancellationToken).ConfigureAwait(false);
        var converter = new CurrencyConverter(await exchangeRateProvider.GetLatestAsync(cancellationToken).ConfigureAwait(false));

        return Result.Success(goals.ToResponses(converter, currency));
    }
}
