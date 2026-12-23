using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.BudgetEstimations.Responses;
using Deed.Application.BudgetEstimations.Specifications;
using Deed.Application.Capitals.Specifications;
using Deed.Application.Dashboard;
using Deed.Application.Exchanges;
using Deed.Application.UserSettings;
using Deed.Domain.Repositories;
using Deed.Domain.Results;

namespace Deed.Application.BudgetEstimations.Queries.GetAll;

internal sealed class GetAllBudgetEstimationsQueryHandler(
    IBudgetEstimationRepository repository,
    ICapitalRepository capitalRepository,
    IUserSettingsRepository userSettingsRepository,
    IExchangeRateProvider exchangeRateProvider,
    IUser user)
    : IQueryHandler<GetAllBudgetEstimationsQuery, IEnumerable<BudgetEstimationResponse>>
{
    public async Task<Result<IEnumerable<BudgetEstimationResponse>>> Handle(
        GetAllBudgetEstimationsQuery query,
        CancellationToken cancellationToken)
    {
        var estimations = await repository
            .GetAllAsync(new BudgetEstimationsByUserSpecification(query.PeriodStart, query.PeriodEnd, user.Id, includeCapital: true), cancellationToken)
            .ConfigureAwait(false);

        var currency = await userSettingsRepository.GetCurrencyAsync(user.Id, cancellationToken).ConfigureAwait(false);
        var converter = new CurrencyConverter(await exchangeRateProvider.GetLatestAsync(cancellationToken).ConfigureAwait(false));
        var capitals = await capitalRepository
            .GetAllAsync(new CapitalsByQueryParamsSpecification(user.Id), cancellationToken)
            .ConfigureAwait(false);

        return Result.Success(estimations.ToResponses(converter, currency, DashboardAggregation.TotalCapital(capitals, converter, currency)));
    }
}
