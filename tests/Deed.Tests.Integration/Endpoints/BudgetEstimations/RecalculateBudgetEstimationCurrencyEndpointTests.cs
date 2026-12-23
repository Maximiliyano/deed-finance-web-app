using System.Net;
using System.Net.Http.Json;
using Deed.Application.Exchanges;
using Deed.Application.Exchanges.Responses;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Infrastructure.Persistence;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Deed.Tests.Integration.Endpoints.BudgetEstimations;

public sealed class RecalculateBudgetEstimationCurrencyEndpointTests(DeedApiFactory factory)
    : IntegrationTest(factory, "api/budget-estimations")
{
    private const string Route = "/api/budget-estimations/recalculate-currency";

    private static readonly List<ExchangeResponse> Rates =
    [
        new("USD", "UAH", 40m, 42m, null),
        new("EUR", "UAH", 44m, 46m, null)
    ];

    private readonly DeedApiFactory _factory = factory;

    [Fact]
    public async Task Recalculate_ConvertsOnlyTheCapitalsForeignCurrencyEstimationsAndIsIdempotent()
    {
        // Arrange
        string userId = NewUserId("recalc");
        HttpClient user = RatesClient(userId, Rates);
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", 0m);
        int otherCapitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", 0m);
        int usd = await SeedAsync(userId, capitalId, 100m, CurrencyType.USD);
        int eur = await SeedAsync(userId, capitalId, 50m, CurrencyType.EUR, completed: true);
        int uah = await SeedAsync(userId, capitalId, 300m, CurrencyType.UAH);
        int otherCapital = await SeedAsync(userId, otherCapitalId, 10m, CurrencyType.USD);
        int unlinked = await SeedAsync(userId, null, 7m, CurrencyType.USD);
        int deleted = await SeedAsync(userId, capitalId, 9m, CurrencyType.USD, deleted: true);
        int foreignUser = await SeedAsync(NewUserId("someone"), capitalId, 20m, CurrencyType.USD);

        // Act
        HttpResponseMessage response = await user.PostAsJsonAsync(Route, new { capitalId });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<int>()).Should().Be(2);
        (await StoredAsync(usd)).Should().Be((4200m, CurrencyType.UAH));
        (await StoredAsync(eur)).Should().Be((2300m, CurrencyType.UAH));
        (await StoredAsync(uah)).Should().Be((300m, CurrencyType.UAH));
        (await StoredAsync(otherCapital)).Should().Be((10m, CurrencyType.USD));
        (await StoredAsync(unlinked)).Should().Be((7m, CurrencyType.USD));
        (await StoredAsync(deleted)).Should().Be((9m, CurrencyType.USD));
        (await StoredAsync(foreignUser)).Should().Be((20m, CurrencyType.USD));

        // Act
        HttpResponseMessage repeated = await user.PostAsJsonAsync(Route, new { capitalId });

        // Assert
        repeated.StatusCode.Should().Be(HttpStatusCode.OK);
        (await repeated.Content.ReadFromJsonAsync<int>()).Should().Be(0);
        (await StoredAsync(usd)).Should().Be((4200m, CurrencyType.UAH));
        (await StoredAsync(eur)).Should().Be((2300m, CurrencyType.UAH));
    }

    [Fact]
    public async Task Recalculate_UsesTheCrossRateAndRoundsToTwoDecimals()
    {
        // Arrange
        string userId = NewUserId("cross");
        HttpClient user = RatesClient(userId, Rates);
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "USD", 0m);
        int eur = await SeedAsync(userId, capitalId, 50m, CurrencyType.EUR);
        int uah = await SeedAsync(userId, capitalId, 1000m, CurrencyType.UAH);

        // Act
        HttpResponseMessage response = await user.PostAsJsonAsync(Route, new { capitalId });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<int>()).Should().Be(2);
        (await StoredAsync(eur)).Should().Be((54.76m, CurrencyType.USD));
        (await StoredAsync(uah)).Should().Be((25m, CurrencyType.USD));
    }

    [Fact]
    public async Task Recalculate_OfAnotherUsersOrUnknownCapital_IsNotFoundAndChangesNothing()
    {
        // Arrange
        string ownerId = NewUserId("owner");
        HttpClient owner = RatesClient(ownerId, Rates);
        int capitalId = await ApiHelpers.CreateCapitalAsync(owner, "UAH", 0m);
        int estimation = await SeedAsync(ownerId, capitalId, 100m, CurrencyType.USD);
        HttpClient stranger = RatesClient(NewUserId("stranger"), Rates);

        // Act
        HttpResponseMessage foreign = await stranger.PostAsJsonAsync(Route, new { capitalId });
        HttpResponseMessage unknown = await owner.PostAsJsonAsync(Route, new { capitalId = int.MaxValue });

        // Assert
        foreign.StatusCode.Should().Be(HttpStatusCode.NotFound);
        unknown.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await StoredAsync(estimation)).Should().Be((100m, CurrencyType.USD));
    }

    [Fact]
    public async Task Recalculate_WithoutAnExchangeRate_FailsAndChangesNothing()
    {
        // Arrange
        string userId = NewUserId("norate");
        HttpClient user = RatesClient(userId, []);
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", 0m);
        int usd = await SeedAsync(userId, capitalId, 100m, CurrencyType.USD);
        int uah = await SeedAsync(userId, capitalId, 300m, CurrencyType.UAH);

        // Act
        HttpResponseMessage response = await user.PostAsJsonAsync(Route, new { capitalId });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Exchange.RateNotFound");
        (await StoredAsync(usd)).Should().Be((100m, CurrencyType.USD));
        (await StoredAsync(uah)).Should().Be((300m, CurrencyType.UAH));
    }

    [Fact]
    public async Task Recalculate_WhenOneRateIsMissing_ChangesNoEstimationAtAll()
    {
        // Arrange
        string userId = NewUserId("partial");
        HttpClient user = RatesClient(userId, [Rates[0]]);
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", 0m);
        int usd = await SeedAsync(userId, capitalId, 100m, CurrencyType.USD);
        int eur = await SeedAsync(userId, capitalId, 50m, CurrencyType.EUR);

        // Act
        HttpResponseMessage response = await user.PostAsJsonAsync(Route, new { capitalId });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await StoredAsync(usd)).Should().Be((100m, CurrencyType.USD));
        (await StoredAsync(eur)).Should().Be((50m, CurrencyType.EUR));
    }

    private HttpClient RatesClient(
        string userId,
        IReadOnlyList<ExchangeResponse> rates)
    {
        HttpClient client = _factory
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
                services.AddSingleton<IExchangeRateProvider>(new FakeExchangeRateProvider(rates))))
            .CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, userId);

        return client;
    }

    private async Task<int> SeedAsync(
        string userId,
        int? capitalId,
        decimal amount,
        CurrencyType currency,
        bool completed = false,
        bool deleted = false)
    {
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        BudgetEstimation estimation = new()
        {
            Description = $"Est_{Guid.NewGuid().ToString("N")[..8]}",
            BudgetAmount = amount,
            BudgetCurrency = currency,
            CapitalId = capitalId,
            PlannedFor = DateTimeOffset.UtcNow,
            IsCompleted = completed,
            IsDeleted = deleted,
            CreatedBy = userId
        };

        db.BudgetEstimations.Add(estimation);
        await db.SaveChangesAsync();

        return estimation.Id;
    }

    private async Task<(decimal Amount, CurrencyType Currency)> StoredAsync(int id)
    {
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        BudgetEstimation estimation = await db.BudgetEstimations
            .IgnoreQueryFilters()
            .AsNoTracking()
            .SingleAsync(e => e.Id == id);

        return (estimation.BudgetAmount, estimation.BudgetCurrency);
    }
}
