using System.Net;
using System.Net.Http.Json;
using Deed.Application.Dashboard.Responses;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;

namespace Deed.Tests.Integration.Endpoints.Dashboard;

public sealed class DashboardMonthlyEndpointTests(DeedApiFactory factory)
    : IntegrationTest(factory, "api/dashboard/monthly")
{
    private const string Year2026 = "periodStart=2026-01-01T00:00:00Z&periodEnd=2027-01-01T00:00:00Z&currency=UAH";

    private static async Task<int> CreateCategoryAsync(
        HttpClient client,
        int type)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/categories", new
        {
            name = $"Cat_{Guid.NewGuid().ToString("N")[..8]}",
            type
        });
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<int>();
    }

    private static async Task<int> CreateExpenseAsync(
        HttpClient client,
        int capitalId,
        int categoryId,
        decimal amount,
        string paymentDate)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/expenses", new
        {
            capitalId,
            categoryId,
            amount,
            paymentDate,
            purpose = "Test",
            tagNames = new string[0]
        });
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<int>();
    }

    private static async Task CreateIncomeAsync(
        HttpClient client,
        int capitalId,
        int categoryId,
        decimal amount,
        string paymentDate)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/incomes", new
        {
            capitalId,
            categoryId,
            amount,
            paymentDate,
            purpose = "Test",
            tags = new string[0]
        });
        response.EnsureSuccessStatusCode();
    }

    private static async Task<DashboardMonthlyResponse> GetMonthlyAsync(
        HttpClient client,
        string query)
    {
        HttpResponseMessage response = await client.GetAsync($"/api/dashboard/monthly?{query}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        return (await response.Content.ReadFromJsonAsync<DashboardMonthlyResponse>())!;
    }

    [Fact]
    public async Task GetMonthly_SplitsTheYearIntoMonthsWithCategoryBreakdown()
    {
        // Arrange
        HttpClient client = ClientFor(NewUserId("monthly"));
        int capitalId = await ApiHelpers.CreateCapitalAsync(client, "UAH", 10000m);
        int food = await CreateCategoryAsync(client, 1);
        int rent = await CreateCategoryAsync(client, 1);
        int salary = await CreateCategoryAsync(client, 2);

        await CreateExpenseAsync(client, capitalId, food, 300m, "2026-01-15T12:00:00+00:00");
        await CreateExpenseAsync(client, capitalId, food, 100m, "2026-01-20T12:00:00+00:00");
        await CreateExpenseAsync(client, capitalId, rent, 50m, "2026-03-05T12:00:00+00:00");
        await CreateIncomeAsync(client, capitalId, salary, 1000m, "2026-02-01T12:00:00+00:00");

        // Act
        DashboardMonthlyResponse monthly = await GetMonthlyAsync(client, Year2026);

        // Assert
        monthly.Currency.Should().Be("UAH");
        monthly.Months.Should().HaveCount(12);
        monthly.Months.Select(m => m.Month).Should().Equal(Enumerable.Range(1, 12));

        DashboardMonthResponse january = monthly.Months[0];
        january.Expense.Should().Be(400m);
        january.Income.Should().Be(0m);
        january.ExpensesByCategory.Should().ContainSingle().Which.Should().BeEquivalentTo(new { CategoryId = food, Amount = 400m, Percentage = 100m });

        DashboardMonthResponse february = monthly.Months[1];
        february.Income.Should().Be(1000m);
        february.Expense.Should().Be(0m);
        february.IncomesByCategory.Should().ContainSingle().Which.CategoryId.Should().Be(salary);

        DashboardMonthResponse march = monthly.Months[2];
        march.Expense.Should().Be(50m);
        march.ExpensesByCategory.Should().ContainSingle().Which.CategoryId.Should().Be(rent);

        monthly.Months.Skip(3).Should().OnlyContain(m => m.Expense == 0m && m.Income == 0m);
    }

    [Fact]
    public async Task GetMonthly_AgreesWithTheYearlySummary()
    {
        // Arrange
        HttpClient client = ClientFor(NewUserId("monthly"));
        int capitalId = await ApiHelpers.CreateCapitalAsync(client, "UAH", 10000m);
        int category = await CreateCategoryAsync(client, 1);

        await CreateExpenseAsync(client, capitalId, category, 120m, "2026-04-02T12:00:00+00:00");
        await CreateExpenseAsync(client, capitalId, category, 80m, "2026-11-30T12:00:00+00:00");

        // Act
        DashboardMonthlyResponse monthly = await GetMonthlyAsync(client, Year2026);
        DashboardSummaryResponse? summary = await client.GetFromJsonAsync<DashboardSummaryResponse>($"/api/dashboard/summary?{Year2026}");

        // Assert
        summary.Should().NotBeNull();
        monthly.Months.Sum(m => m.Expense).Should().Be(summary!.TotalExpense);
        monthly.Months[3].Expense.Should().Be(120m);
        monthly.Months[10].Expense.Should().Be(80m);
    }

    [Fact]
    public async Task GetMonthly_LeavesOutDeletedRowsAndOtherUsersAndOtherYears()
    {
        // Arrange
        HttpClient client = ClientFor(NewUserId("monthly"));
        HttpClient other = ClientFor(NewUserId("monthly-other"));
        int capitalId = await ApiHelpers.CreateCapitalAsync(client, "UAH", 10000m);
        int otherCapitalId = await ApiHelpers.CreateCapitalAsync(other, "UAH", 10000m);
        int category = await CreateCategoryAsync(client, 1);

        await CreateExpenseAsync(client, capitalId, category, 300m, "2026-05-10T12:00:00+00:00");
        int deleted = await CreateExpenseAsync(client, capitalId, category, 40m, "2026-05-11T12:00:00+00:00");
        await CreateExpenseAsync(client, capitalId, category, 999m, "2025-05-10T12:00:00+00:00");
        await CreateExpenseAsync(other, otherCapitalId, category, 777m, "2026-05-10T12:00:00+00:00");

        HttpResponseMessage delete = await client.DeleteAsync($"/api/expenses/{deleted}");
        delete.EnsureSuccessStatusCode();

        // Act
        DashboardMonthlyResponse monthly = await GetMonthlyAsync(client, Year2026);

        // Assert
        monthly.Months[4].Expense.Should().Be(300m);
        monthly.Months.Sum(m => m.Expense).Should().Be(300m);
    }

    [Fact]
    public async Task GetMonthly_FiltersByTheSelectedCapitals()
    {
        // Arrange
        HttpClient client = ClientFor(NewUserId("monthly"));
        int first = await ApiHelpers.CreateCapitalAsync(client, "UAH", 10000m);
        int second = await ApiHelpers.CreateCapitalAsync(client, "UAH", 10000m);
        int category = await CreateCategoryAsync(client, 1);

        await CreateExpenseAsync(client, first, category, 50m, "2026-03-05T12:00:00+00:00");
        await CreateExpenseAsync(client, second, category, 70m, "2026-03-06T12:00:00+00:00");

        // Act
        DashboardMonthlyResponse all = await GetMonthlyAsync(client, Year2026);
        DashboardMonthlyResponse onlyFirst = await GetMonthlyAsync(client, $"{Year2026}&capitalIds={first}");
        DashboardMonthlyResponse both = await GetMonthlyAsync(client, $"{Year2026}&capitalIds={first}&capitalIds={second}");

        // Assert
        all.Months[2].Expense.Should().Be(120m);
        onlyFirst.Months[2].Expense.Should().Be(50m);
        both.Months[2].Expense.Should().Be(120m);
    }

    [Theory]
    [InlineData("periodStart=2026-01-01T00:00:00Z&periodEnd=2026-01-01T00:00:00Z")]
    [InlineData("periodStart=2026-01-01T00:00:00Z&periodEnd=2027-03-01T00:00:00Z")]
    [InlineData("periodStart=2026-01-01T00:00:00Z&periodEnd=2027-01-01T00:00:00Z&currency=None")]
    [InlineData("periodEnd=2027-01-01T00:00:00Z")]
    public async Task GetMonthly_RejectsAnInvalidPeriodOrCurrencyAndChangesNothing(string query)
    {
        // Arrange
        HttpClient client = ClientFor(NewUserId("monthly"));
        int capitalId = await ApiHelpers.CreateCapitalAsync(client, "UAH", 10000m);
        int category = await CreateCategoryAsync(client, 1);
        await CreateExpenseAsync(client, capitalId, category, 25m, "2026-02-02T12:00:00+00:00");
        decimal balanceBefore = (await ApiHelpers.GetCapitalAsync(client, capitalId)).Balance;

        // Act
        HttpResponseMessage response = await client.GetAsync($"/api/dashboard/monthly?{query}");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ApiHelpers.GetCapitalAsync(client, capitalId)).Balance.Should().Be(balanceBefore);
        (await GetMonthlyAsync(client, Year2026)).Months[1].Expense.Should().Be(25m);
    }
}
