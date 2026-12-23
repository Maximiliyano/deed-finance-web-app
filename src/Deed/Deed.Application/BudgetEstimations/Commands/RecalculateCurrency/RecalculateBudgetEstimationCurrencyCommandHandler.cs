using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.BudgetEstimations.Specifications;
using Deed.Application.Capitals.Specifications;
using Deed.Application.Exchanges;
using Deed.Domain.Entities;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.BudgetEstimations.Commands.RecalculateCurrency;

internal sealed class RecalculateBudgetEstimationCurrencyCommandHandler(
    IBudgetEstimationRepository repository,
    ICapitalRepository capitalRepository,
    IExchangeRateProvider exchangeRateProvider,
    IUnitOfWork unitOfWork,
    IUser user)
    : ICommandHandler<RecalculateBudgetEstimationCurrencyCommand, int>
{
    public async Task<Result<int>> Handle(
        RecalculateBudgetEstimationCurrencyCommand command,
        CancellationToken cancellationToken)
    {
        var capital = await capitalRepository
            .GetAsync(new CapitalByIdSpecification(command.CapitalId, user.Id), cancellationToken)
            .ConfigureAwait(false);

        if (capital is null)
        {
            return Result.Failure<int>(DomainErrors.General.NotFound("capital"));
        }

        var estimations = (await repository
            .GetAllAsync(new BudgetEstimationsToConvertSpecification(capital.Id, capital.Currency, user.Id), cancellationToken)
            .ConfigureAwait(false))
            .ToList();

        if (estimations.Count == 0)
        {
            return Result.Success(0);
        }

        var converter = new CurrencyConverter(await exchangeRateProvider.GetLatestAsync(cancellationToken).ConfigureAwait(false));
        var converted = new List<(BudgetEstimation Estimation, decimal Amount)>(estimations.Count);

        foreach (var estimation in estimations)
        {
            if (!converter.TryConvert(estimation.BudgetAmount, estimation.BudgetCurrency, capital.Currency, out var amount))
            {
                return Result.Failure<int>(DomainErrors.Exchange.RateNotFound);
            }

            converted.Add((estimation, Math.Round(amount, 2, MidpointRounding.AwayFromZero)));
        }

        foreach (var (estimation, amount) in converted)
        {
            estimation.BudgetAmount = amount;
            estimation.BudgetCurrency = capital.Currency;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Information("{Count} budget estimations of capital {CapitalId} recalculated to {Currency}", converted.Count, capital.Id, capital.Currency);

        return Result.Success(converted.Count);
    }
}
