using System.Net;
using System.Net.Http.Json;
using Deed.Application.Goals.Responses;
using Deed.Tests.Integration.Endpoints.BudgetEstimations;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;

namespace Deed.Tests.Integration.Endpoints.Goals;

public sealed class GoalRemainingAmountEndpointTests(DeedApiFactory factory)
    : IntegrationTest(factory, "api/goals")
{
    private readonly DeedApiFactory _factory = factory;

    [Fact]
    public async Task List_ReturnsTheRemainingAmountInTheUserCurrencyAndFollowsUpdates()
    {
        // Arrange
        HttpClient user = FakeRatesClient.Create(_factory, NewUserId("goals"), FakeRatesClient.UsdUahRates);
        await ApiHelpers.SaveSettingsAsync(user, "UAH");
        int usd = await CreateGoalAsync(user, "USD", 1000m, 100m);
        int overfunded = await CreateGoalAsync(user, "UAH", 500m, 800m);
        int plain = await CreateGoalAsync(user, "UAH", 200m, 0m);

        // Act
        List<GoalResponse> first = await ListAsync(user);

        // Assert
        first.Single(g => g.Id == usd).RemainingInUserCurrency.Should().Be(37800m);
        first.Single(g => g.Id == overfunded).RemainingInUserCurrency.Should().Be(-300m);
        first.Single(g => g.Id == plain).RemainingInUserCurrency.Should().Be(200m);

        // Act
        HttpResponseMessage update = await user.PutAsJsonAsync($"/api/goals/{usd}", new
        {
            title = "Updated",
            targetAmount = 1000m,
            currency = "USD",
            currentAmount = 1000m,
            deadline = (string?)null,
            note = (string?)null,
            isCompleted = false
        });
        List<GoalResponse> second = await ListAsync(user);

        // Assert
        update.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.NoContent);
        second.Single(g => g.Id == usd).RemainingInUserCurrency.Should().Be(0m);
        second.Single(g => g.Id == plain).RemainingInUserCurrency.Should().Be(200m);
    }

    [Fact]
    public async Task List_ConvertsIntoTheSavedUserCurrency()
    {
        // Arrange
        HttpClient user = FakeRatesClient.Create(_factory, NewUserId("goalsusd"), FakeRatesClient.UsdUahRates);
        await ApiHelpers.SaveSettingsAsync(user, "USD");
        int goal = await CreateGoalAsync(user, "UAH", 4000m, 0m);

        // Act
        List<GoalResponse> list = await ListAsync(user);

        // Assert
        list.Single(g => g.Id == goal).RemainingInUserCurrency.Should().Be(100m);
    }

    [Fact]
    public async Task List_DoesNotShowAnotherUsersGoals()
    {
        // Arrange
        HttpClient owner = FakeRatesClient.Create(_factory, NewUserId("goalowner"), FakeRatesClient.UsdUahRates);
        int goal = await CreateGoalAsync(owner, "UAH", 100m, 0m);
        HttpClient stranger = FakeRatesClient.Create(_factory, NewUserId("goalstranger"), FakeRatesClient.UsdUahRates);

        // Act
        List<GoalResponse> strangerList = await ListAsync(stranger);

        // Assert
        strangerList.Should().NotContain(g => g.Id == goal);
        (await ListAsync(owner)).Should().Contain(g => g.Id == goal);
    }

    private static async Task<int> CreateGoalAsync(
        HttpClient client,
        string currency,
        decimal target,
        decimal current)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/goals", new
        {
            title = $"Goal_{Guid.NewGuid().ToString("N")[..8]}",
            targetAmount = target,
            currency,
            currentAmount = current,
            deadline = (string?)null,
            note = (string?)null
        });

        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<int>();
    }

    private static async Task<List<GoalResponse>> ListAsync(HttpClient client)
    {
        HttpResponseMessage response = await client.GetAsync("/api/goals");

        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<List<GoalResponse>>())!;
    }
}
