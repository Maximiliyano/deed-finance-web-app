using Deed.Application.Exchanges;
using Deed.Application.Exchanges.Responses;

namespace Deed.Tests.Integration.Endpoints.BudgetEstimations;

internal sealed class FakeExchangeRateProvider(
    IReadOnlyList<ExchangeResponse> rates)
    : IExchangeRateProvider
{
    public Task<IReadOnlyList<ExchangeResponse>> GetLatestAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(rates);
}
