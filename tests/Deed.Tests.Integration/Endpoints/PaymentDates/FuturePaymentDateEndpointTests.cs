using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Deed.Application.Expenses.Responses;
using Deed.Application.Incomes.Responses;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;

namespace Deed.Tests.Integration.Endpoints.PaymentDates;

public sealed class FuturePaymentDateEndpointTests(DeedApiFactory factory)
    : IntegrationTest(factory, "api/incomes")
{
    private static string FutureDate => DateTimeOffset.UtcNow.AddDays(5).ToString("O");

    private static string PastDate => DateTimeOffset.UtcNow.AddDays(-10).ToString("O");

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

    private static async Task<List<IncomeResponse>> ListIncomesAsync(
        HttpClient client,
        int capitalId)
    {
        HttpResponseMessage response = await client.GetAsync("/api/incomes");

        if (response.StatusCode == HttpStatusCode.NoContent)
        {
            return [];
        }

        response.EnsureSuccessStatusCode();
        List<IncomeResponse>? body = await response.Content.ReadFromJsonAsync<List<IncomeResponse>>();

        return body?.Where(i => i.CapitalId == capitalId).ToList() ?? [];
    }

    private static async Task<List<ExpenseResponse>> ListExpensesAsync(
        HttpClient client,
        int capitalId)
    {
        HttpResponseMessage response = await client.GetAsync($"/api/expenses?capitalId={capitalId}");

        if (response.StatusCode == HttpStatusCode.NoContent)
        {
            return [];
        }

        response.EnsureSuccessStatusCode();
        List<CategoryExpenseResponse>? body = await response.Content.ReadFromJsonAsync<List<CategoryExpenseResponse>>();

        return body?.SelectMany(c => c.Expenses).Where(e => e.CapitalId == capitalId).ToList() ?? [];
    }

    private static Task<HttpResponseMessage> PostIncomeAsync(
        HttpClient client,
        int capitalId,
        int categoryId,
        string paymentDate) =>
        client.PostAsJsonAsync("/api/incomes", new
        {
            capitalId,
            categoryId,
            amount = 500m,
            paymentDate,
            purpose = "Salary",
            tags = Array.Empty<string>()
        });

    [Fact]
    public async Task Income_FutureDate_IsRejectedOnCreateAndUpdateAndNothingChanges()
    {
        // Arrange
        HttpClient client = ClientFor(NewUserId("future-income"));
        int capitalId = await ApiHelpers.CreateCapitalAsync(client, "UAH", 1000m);
        int categoryId = await CreateCategoryAsync(client, 2);

        // Act
        HttpResponseMessage rejectedCreate = await PostIncomeAsync(client, capitalId, categoryId, FutureDate);

        // Assert
        rejectedCreate.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ApiHelpers.GetCapitalAsync(client, capitalId)).Balance.Should().Be(1000m);
        (await ListIncomesAsync(client, capitalId)).Should().BeEmpty();

        // Act
        string pastDate = PastDate;
        HttpResponseMessage accepted = await PostIncomeAsync(client, capitalId, categoryId, pastDate);
        int incomeId = await accepted.Content.ReadFromJsonAsync<int>();

        // Assert
        accepted.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.GetCapitalAsync(client, capitalId)).Balance.Should().Be(1500m);
        List<IncomeResponse> stored = await ListIncomesAsync(client, capitalId);
        stored.Should().ContainSingle().Which.PaymentDate.Should().BeCloseTo(DateTimeOffset.Parse(pastDate, CultureInfo.InvariantCulture), TimeSpan.FromSeconds(1));
        DateTimeOffset storedDate = stored[0].PaymentDate;

        // Act
        HttpResponseMessage rejectedUpdate = await client.PutAsJsonAsync("/api/incomes", new
        {
            id = incomeId,
            paymentDate = FutureDate
        });

        // Assert
        rejectedUpdate.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        List<IncomeResponse> afterRejectedUpdate = await ListIncomesAsync(client, capitalId);
        afterRejectedUpdate.Should().ContainSingle().Which.PaymentDate.Should().Be(storedDate);
        (await ApiHelpers.GetCapitalAsync(client, capitalId)).Balance.Should().Be(1500m);

        // Act
        string earlier = DateTimeOffset.UtcNow.AddDays(-20).ToString("O");
        HttpResponseMessage acceptedUpdate = await client.PutAsJsonAsync("/api/incomes", new
        {
            id = incomeId,
            paymentDate = earlier
        });

        // Assert
        acceptedUpdate.StatusCode.Should().Be(HttpStatusCode.OK);
        List<IncomeResponse> afterUpdate = await ListIncomesAsync(client, capitalId);
        afterUpdate.Should().ContainSingle().Which.PaymentDate.Should().BeCloseTo(DateTimeOffset.Parse(earlier, CultureInfo.InvariantCulture), TimeSpan.FromSeconds(1));
        (await ApiHelpers.GetCapitalAsync(client, capitalId)).Balance.Should().Be(1500m);
    }

    [Fact]
    public async Task Expense_FutureDate_IsRejectedAndNothingChanges()
    {
        // Arrange
        HttpClient client = ClientFor(NewUserId("future-expense"));
        int capitalId = await ApiHelpers.CreateCapitalAsync(client, "UAH", 1000m);
        int categoryId = await CreateCategoryAsync(client, 1);

        // Act
        HttpResponseMessage rejected = await client.PostAsJsonAsync("/api/expenses", new
        {
            capitalId,
            categoryId,
            amount = 100m,
            paymentDate = FutureDate,
            purpose = "Test",
            tagNames = Array.Empty<string>()
        });

        // Assert
        rejected.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ApiHelpers.GetCapitalAsync(client, capitalId)).Balance.Should().Be(1000m);
        (await ListExpensesAsync(client, capitalId)).Should().BeEmpty();

        // Act
        HttpResponseMessage accepted = await client.PostAsJsonAsync("/api/expenses", new
        {
            capitalId,
            categoryId,
            amount = 100m,
            paymentDate = PastDate,
            purpose = "Test",
            tagNames = Array.Empty<string>()
        });

        // Assert
        accepted.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.GetCapitalAsync(client, capitalId)).Balance.Should().Be(900m);
        (await ListExpensesAsync(client, capitalId)).Should().ContainSingle();
    }

    [Fact]
    public async Task PayUtilityBill_FutureDate_IsRejectedAndNothingChanges()
    {
        // Arrange
        HttpClient client = ClientFor(NewUserId("future-bill"));
        int capitalId = await ApiHelpers.CreateCapitalAsync(client, "UAH", 1000m);
        int categoryId = await CreateCategoryAsync(client, 1);

        HttpResponseMessage created = await client.PostAsJsonAsync("/api/utility-bills", new
        {
            name = "Internet",
            estimatedAmount = 100m,
            currency = "UAH",
            dueDayOfMonth = 5,
            capitalId,
            categoryId,
            isActive = true
        });
        created.EnsureSuccessStatusCode();
        int billId = await created.Content.ReadFromJsonAsync<int>();

        // Act
        HttpResponseMessage rejected = await client.PostAsJsonAsync($"/api/utility-bills/{billId}/pay", new
        {
            amount = 100m,
            paymentDate = FutureDate
        });

        // Assert
        rejected.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ApiHelpers.GetCapitalAsync(client, capitalId)).Balance.Should().Be(1000m);
        (await ListExpensesAsync(client, capitalId)).Should().BeEmpty();

        // Act
        string pastDate = PastDate;
        HttpResponseMessage accepted = await client.PostAsJsonAsync($"/api/utility-bills/{billId}/pay", new
        {
            amount = 100m,
            paymentDate = pastDate
        });

        // Assert
        accepted.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.GetCapitalAsync(client, capitalId)).Balance.Should().Be(900m);
        (await ListExpensesAsync(client, capitalId)).Should().ContainSingle()
            .Which.PaymentDate.Should().BeCloseTo(DateTimeOffset.Parse(pastDate, CultureInfo.InvariantCulture), TimeSpan.FromSeconds(1));
    }
}
