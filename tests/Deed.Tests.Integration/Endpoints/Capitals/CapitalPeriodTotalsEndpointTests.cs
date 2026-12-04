using System.Net;
using System.Net.Http.Json;
using Deed.Application.Capitals.Responses;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;

namespace Deed.Tests.Integration.Endpoints.Capitals;

public sealed class CapitalPeriodTotalsEndpointTests(DeedApiFactory factory)
    : IntegrationTest(factory, "api/capitals")
{
    private static async Task<List<CapitalPeriodTotalsResponse>> TotalsAsync(
        HttpClient client,
        DateTime? start = null,
        DateTime? end = null)
    {
        List<string> query = [];

        if (start is not null)
        {
            query.Add($"periodStart={Uri.EscapeDataString(start.Value.ToString("O"))}");
        }

        if (end is not null)
        {
            query.Add($"periodEnd={Uri.EscapeDataString(end.Value.ToString("O"))}");
        }

        HttpResponseMessage response = await client.GetAsync($"/api/capitals/period-totals?{string.Join('&', query)}");

        if (response.StatusCode == HttpStatusCode.NoContent)
        {
            return [];
        }

        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<List<CapitalPeriodTotalsResponse>>() ?? [];
    }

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

    private static async Task<int> AddExpenseAsync(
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
            tagNames = Array.Empty<string>()
        });
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<int>();
    }

    private static async Task AddIncomeAsync(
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
            tags = Array.Empty<string>()
        });
        response.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task PeriodTotals_CountOnlyRecordsInsideTheRangePerCapitalAndIgnoreDeletedAndForeignOnes()
    {
        // Arrange
        HttpClient user = ClientFor(NewUserId("period"));
        int first = await ApiHelpers.CreateCapitalAsync(user, "UAH", 5000m);
        int second = await ApiHelpers.CreateCapitalAsync(user, "UAH", 5000m);
        int expenseCategory = await CreateCategoryAsync(user, 1);
        int incomeCategory = await CreateCategoryAsync(user, 2);

        await AddExpenseAsync(user, first, expenseCategory, 100m, "2020-03-05T10:00:00+00:00");
        int lastMinute = await AddExpenseAsync(user, first, expenseCategory, 40m, "2020-03-31T23:30:00+00:00");
        await AddExpenseAsync(user, first, expenseCategory, 70m, "2020-04-01T00:00:00+00:00");
        await AddExpenseAsync(user, second, expenseCategory, 10m, "2020-03-15T08:00:00+00:00");
        await AddIncomeAsync(user, first, incomeCategory, 500m, "2020-03-10T09:00:00+00:00");
        await AddIncomeAsync(user, first, incomeCategory, 25m, "2020-02-28T09:00:00+00:00");

        DateTime marchStart = new(2020, 3, 1, 0, 0, 0, DateTimeKind.Utc);
        DateTime aprilStart = new(2020, 4, 1, 0, 0, 0, DateTimeKind.Utc);

        // Act
        List<CapitalPeriodTotalsResponse> march = await TotalsAsync(user, marchStart, aprilStart);

        // Assert
        march.Should().HaveCount(2);
        CapitalPeriodTotalsResponse marchFirst = march.Single(t => t.CapitalId == first);
        marchFirst.Income.Should().Be(500m, "the February income lies before the range");
        marchFirst.Expense.Should().Be(140m, "the expense at 23:30 on 31 March is inside and the one at 00:00 on 1 April is not");
        marchFirst.TransferIn.Should().Be(0m);
        marchFirst.TransferOut.Should().Be(0m);
        CapitalPeriodTotalsResponse marchSecond = march.Single(t => t.CapitalId == second);
        marchSecond.Expense.Should().Be(10m);
        marchSecond.Income.Should().Be(0m);

        // Act
        List<CapitalPeriodTotalsResponse> april = await TotalsAsync(user, aprilStart, aprilStart.AddMonths(1));

        // Assert
        april.Single(t => t.CapitalId == first).Expense.Should().Be(70m);
        april.Single(t => t.CapitalId == first).Income.Should().Be(0m);
        april.Single(t => t.CapitalId == second).Expense.Should().Be(0m);

        // Act
        HttpResponseMessage transfer = await user.PostAsJsonAsync("/api/transfers", new
        {
            sourceCapitalId = first,
            destinationCapitalId = second,
            amount = 30m,
            destinationAmount = 30m
        });
        transfer.EnsureSuccessStatusCode();
        List<CapitalPeriodTotalsResponse> today = await TotalsAsync(user, DateTime.UtcNow.Date.AddDays(-1), DateTime.UtcNow.Date.AddDays(2));
        List<CapitalPeriodTotalsResponse> oldRange = await TotalsAsync(user, marchStart, aprilStart);

        // Assert
        today.Single(t => t.CapitalId == first).TransferOut.Should().Be(30m);
        today.Single(t => t.CapitalId == second).TransferIn.Should().Be(30m);
        today.Single(t => t.CapitalId == first).Expense.Should().Be(0m);
        oldRange.Single(t => t.CapitalId == first).TransferOut.Should().Be(0m, "the transfer happened today, not in March 2020");

        // Act
        HttpResponseMessage deleted = await user.DeleteAsync($"/api/expenses/{lastMinute}");
        List<CapitalPeriodTotalsResponse> afterDelete = await TotalsAsync(user, marchStart, aprilStart);

        // Assert
        deleted.IsSuccessStatusCode.Should().BeTrue();
        afterDelete.Single(t => t.CapitalId == first).Expense.Should().Be(100m, "a deleted expense no longer counts");

        // Act
        List<CapitalPeriodTotalsResponse> allTime = await TotalsAsync(user);
        List<CapitalResponse> capitals = await ApiHelpers.ListCapitalsAsync(user);

        // Assert
        foreach (CapitalResponse capital in capitals)
        {
            CapitalPeriodTotalsResponse totals = allTime.Single(t => t.CapitalId == capital.Id);
            totals.Income.Should().Be(capital.TotalIncome);
            totals.Expense.Should().Be(capital.TotalExpense);
            totals.TransferIn.Should().Be(capital.TotalTransferIn);
            totals.TransferOut.Should().Be(capital.TotalTransferOut);
        }

        // Act
        List<CapitalPeriodTotalsResponse> foreign = await TotalsAsync(ClientFor(NewUserId("other")), marchStart, aprilStart);

        // Assert
        foreign.Should().NotContain(t => t.CapitalId == first || t.CapitalId == second);
    }
}
