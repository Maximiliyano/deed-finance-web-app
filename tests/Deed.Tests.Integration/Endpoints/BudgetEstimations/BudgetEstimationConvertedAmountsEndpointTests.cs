using System.Net.Http.Json;
using Deed.Application.BudgetEstimations.Responses;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Infrastructure.Persistence;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace Deed.Tests.Integration.Endpoints.BudgetEstimations;

public sealed class BudgetEstimationConvertedAmountsEndpointTests(DeedApiFactory factory)
    : IntegrationTest(factory, "api/budget-estimations")
{
    private readonly DeedApiFactory _factory = factory;

    [Fact]
    public async Task List_ReturnsConvertedAmountCapitalLeftAndPercentAndFollowsTheCapitals()
    {
        // Arrange
        string userId = NewUserId("conv");
        HttpClient user = FakeRatesClient.Create(_factory, userId, FakeRatesClient.UsdUahRates);
        await ApiHelpers.SaveSettingsAsync(user, "USD");
        int uah = await ApiHelpers.CreateCapitalAsync(user, "UAH", 10000m);
        await ApiHelpers.CreateCapitalAsync(user, "USD", 100m);
        int inUah = await SeedAsync(userId, uah, 4200m, CurrencyType.UAH);
        int usdOnUah = await SeedAsync(userId, uah, 100m, CurrencyType.USD);
        int unlinked = await SeedAsync(userId, null, 50m, CurrencyType.USD);

        // Act
        List<BudgetEstimationResponse> first = await ListCurrentMonthAsync(user);

        // Assert
        BudgetEstimationResponse a = first.Single(e => e.Id == inUah);
        a.BudgetAmountInUserCurrency.Should().Be(105m);
        a.CapitalCurrency.Should().Be("UAH");
        a.CapitalLeft.Should().Be(5800m);
        a.PercentOfCapital.Should().Be(30);
        BudgetEstimationResponse b = first.Single(e => e.Id == usdOnUah);
        b.BudgetAmountInUserCurrency.Should().Be(100m);
        b.CapitalLeft.Should().Be(5800m);
        b.PercentOfCapital.Should().Be(29);
        BudgetEstimationResponse c = first.Single(e => e.Id == unlinked);
        c.BudgetAmountInUserCurrency.Should().Be(50m);
        c.CapitalCurrency.Should().BeNull();
        c.CapitalLeft.Should().BeNull();
        c.PercentOfCapital.Should().Be(14);

        // Act
        await ApiHelpers.CreateCapitalAsync(user, "USD", 400m);
        List<BudgetEstimationResponse> second = await ListCurrentMonthAsync(user);

        // Assert
        second.Single(e => e.Id == inUah).PercentOfCapital.Should().Be(14);
        second.Single(e => e.Id == usdOnUah).PercentOfCapital.Should().Be(13);
        second.Single(e => e.Id == unlinked).PercentOfCapital.Should().Be(7);
        second.Single(e => e.Id == inUah).CapitalLeft.Should().Be(5800m);
    }

    [Fact]
    public async Task List_WithoutAnyCountedCapital_ReturnsZeroPercentAndNoCapitalLeft()
    {
        // Arrange
        string userId = NewUserId("nocap");
        HttpClient user = FakeRatesClient.Create(_factory, userId, FakeRatesClient.UsdUahRates);
        await ApiHelpers.SaveSettingsAsync(user, "UAH");
        int estimation = await SeedAsync(userId, null, 10m, CurrencyType.USD);

        // Act
        BudgetEstimationResponse item = (await ListCurrentMonthAsync(user)).Single(e => e.Id == estimation);

        // Assert
        item.BudgetAmountInUserCurrency.Should().Be(420m);
        item.PercentOfCapital.Should().Be(0);
        item.CapitalLeft.Should().BeNull();
    }

    [Fact]
    public async Task List_WithoutExchangeRates_KeepsTheOriginalAmount()
    {
        // Arrange
        string userId = NewUserId("norates");
        HttpClient user = FakeRatesClient.Create(_factory, userId, []);
        await ApiHelpers.SaveSettingsAsync(user, "UAH");
        int estimation = await SeedAsync(userId, null, 10m, CurrencyType.USD);

        // Act
        BudgetEstimationResponse item = (await ListCurrentMonthAsync(user)).Single(e => e.Id == estimation);

        // Assert
        item.BudgetAmountInUserCurrency.Should().Be(10m);
    }

    [Fact]
    public async Task List_DoesNotShowAnotherUsersEstimationsOrCapitals()
    {
        // Arrange
        string ownerId = NewUserId("owner");
        HttpClient owner = FakeRatesClient.Create(_factory, ownerId, FakeRatesClient.UsdUahRates);
        await ApiHelpers.CreateCapitalAsync(owner, "UAH", 10000m);
        int estimation = await SeedAsync(ownerId, null, 10m, CurrencyType.USD);
        HttpClient stranger = FakeRatesClient.Create(_factory, NewUserId("stranger"), FakeRatesClient.UsdUahRates);

        // Act
        List<BudgetEstimationResponse> strangerList = await ListCurrentMonthAsync(stranger);
        BudgetEstimationResponse ownerItem = (await ListCurrentMonthAsync(owner)).Single(e => e.Id == estimation);

        // Assert
        strangerList.Should().NotContain(e => e.Id == estimation);
        ownerItem.PercentOfCapital.Should().BeGreaterThan(0);
    }

    private static async Task<List<BudgetEstimationResponse>> ListCurrentMonthAsync(HttpClient client)
    {
        DateTime now = DateTime.UtcNow;
        DateTimeOffset start = new(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/budget-estimations/all", new
        {
            periodStart = start,
            periodEnd = start.AddMonths(1)
        });

        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<List<BudgetEstimationResponse>>())!;
    }

    private async Task<int> SeedAsync(
        string userId,
        int? capitalId,
        decimal amount,
        CurrencyType currency)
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
            CreatedBy = userId
        };

        db.BudgetEstimations.Add(estimation);
        await db.SaveChangesAsync();

        return estimation.Id;
    }
}
