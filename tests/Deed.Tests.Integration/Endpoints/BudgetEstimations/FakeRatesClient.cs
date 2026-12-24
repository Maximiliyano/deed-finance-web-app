using Deed.Application.Exchanges;
using Deed.Application.Exchanges.Responses;
using Deed.Tests.Integration.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Deed.Tests.Integration.Endpoints.BudgetEstimations;

internal static class FakeRatesClient
{
    internal static readonly IReadOnlyList<ExchangeResponse> UsdUahRates =
    [
        new("USD", "UAH", 40m, 42m, null)
    ];

    internal static HttpClient Create(
        DeedApiFactory factory,
        string userId,
        IReadOnlyList<ExchangeResponse> rates)
    {
        HttpClient client = factory
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.AddSingleton<IExchangeRateProvider>(new FakeExchangeRateProvider(rates))))
            .CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, userId);

        return client;
    }
}
