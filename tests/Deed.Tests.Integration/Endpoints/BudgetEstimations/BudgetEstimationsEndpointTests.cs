using System.Net;
using System.Net.Http.Json;
using Deed.Application.BudgetEstimations.Recurring;
using Deed.Application.BudgetEstimations.Responses;
using Deed.Application.Dashboard.Responses;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Infrastructure.Persistence;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Deed.Tests.Integration.Endpoints.BudgetEstimations;

public sealed class BudgetEstimationsEndpointTests(DeedApiFactory factory)
    : IntegrationTest(factory, "api/budget-estimations")
{
    private static DateTimeOffset StartOfCurrentMonth()
    {
        DateTime now = DateTime.UtcNow;

        return new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero);
    }

    private static async Task<List<BudgetEstimationResponse>> ListCurrentMonthAsync(HttpClient client)
    {
        DateTimeOffset start = StartOfCurrentMonth();

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/budget-estimations/all", new
        {
            periodStart = start,
            periodEnd = start.AddMonths(1)
        });

        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<List<BudgetEstimationResponse>>())!;
    }

    private async Task<int> SeedEstimationAsync(
        string userId,
        string description,
        DateTimeOffset plannedFor,
        bool repeat,
        int? capitalId = null,
        bool completed = false,
        bool deleted = false)
    {
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        BudgetEstimation estimation = new()
        {
            Description = description,
            BudgetAmount = 500m,
            BudgetCurrency = CurrencyType.UAH,
            CapitalId = capitalId,
            PlannedFor = plannedFor,
            RepeatMonthly = repeat,
            IsCompleted = completed,
            IsDeleted = deleted,
            CreatedBy = userId
        };

        db.BudgetEstimations.Add(estimation);
        await db.SaveChangesAsync();

        return estimation.Id;
    }

    private async Task<int> RunRecurringJobAsync()
    {
        using IServiceScope scope = CreateDbScope();

        return await scope.ServiceProvider.GetRequiredService<IRecurringBudgetEstimationService>().CreateDueAsync(CancellationToken.None);
    }

    private async Task<int> CreateEstimationAsync()
    {
        HttpResponseMessage response = await Client.PostAsJsonAsync("/api/budget-estimations", new
        {
            description = $"Est_{Guid.NewGuid().ToString("N")[..8]}",
            budgetAmount = 500m,
            budgetCurrency = nameof(CurrencyType.UAH),
            capitalId = (int?)null
        });
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<int>();
    }

    [Fact]
    public async Task CreateEstimation_ReturnsId()
    {
        int id = await CreateEstimationAsync();

        id.Should().BeGreaterThan(0);
    }
    
    public static IEnumerable<object[]> EstimationsTestData
    {
        get
        {
            DateTime today = DateTime.SpecifyKind(DateTime.UtcNow.Date, DateTimeKind.Utc);

            return
            [
                // Day
                [today, today.AddDays(1)],

                // Month
                [
                    new DateTime(today.Year, today.Month, 1, 0, 0, 0, DateTimeKind.Utc),
                    new DateTime(today.Year, today.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1)
                ],

                // Year
                [
                    new DateTime(today.Year, 1, 1, 0, 0, 0, DateTimeKind.Utc),
                    new DateTime(today.Year + 1, 1, 1, 0, 0, 0, DateTimeKind.Utc)
                ]
            ];
        }
    }
    
    [Theory]
    [MemberData(nameof(EstimationsTestData))]
    public async Task GetAllEstimations_ReturnsResults(
        DateTime periodStart,
        DateTime periodEnd)
    {
        int id = await CreateEstimationAsync();

        HttpResponseMessage response = await Client.PostAsJsonAsync("/api/budget-estimations/all", new
        {
            periodStart,
            periodEnd,
        });
        var estimations = await response.Content.ReadFromJsonAsync<IEnumerable<BudgetEstimationResponse>>();
        Assert.NotNull(estimations);
        Assert.Contains(estimations, e => e.Id.Equals(id));
        response.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task RepeatMonthly_IsStoredReturnedKeptByAPartialUpdateAndClearedExplicitly()
    {
        // Arrange
        string userId = NewUserId("repeat");
        HttpClient user = ClientFor(userId);
        DateTimeOffset planned = StartOfCurrentMonth().AddDays(9);
        string description = $"Rent_{Guid.NewGuid().ToString("N")[..8]}";

        // Act
        HttpResponseMessage created = await user.PostAsJsonAsync("/api/budget-estimations", new
        {
            description,
            budgetAmount = 500m,
            budgetCurrency = nameof(CurrencyType.UAH),
            capitalId = (int?)null,
            plannedFor = planned,
            repeatMonthly = true
        });

        // Assert
        created.StatusCode.Should().Be(HttpStatusCode.OK);
        int id = await created.Content.ReadFromJsonAsync<int>();
        (await ListCurrentMonthAsync(user)).Single(e => e.Id == id).RepeatMonthly.Should().BeTrue();

        // Act
        HttpResponseMessage partial = await user.PutAsJsonAsync($"/api/budget-estimations/{id}", new
        {
            description,
            budgetAmount = 700m,
            budgetCurrency = nameof(CurrencyType.UAH),
            capitalId = (int?)null,
            isCompleted = false
        });

        // Assert
        partial.StatusCode.Should().Be(HttpStatusCode.NoContent);
        BudgetEstimationResponse kept = (await ListCurrentMonthAsync(user)).Single(e => e.Id == id);
        kept.BudgetAmount.Should().Be(700m);
        kept.RepeatMonthly.Should().BeTrue("an update that does not mention the flag must not clear it");

        // Act
        HttpResponseMessage foreign = await ClientFor(NewUserId("other")).PutAsJsonAsync($"/api/budget-estimations/{id}", new
        {
            description,
            budgetAmount = 700m,
            budgetCurrency = nameof(CurrencyType.UAH),
            capitalId = (int?)null,
            isCompleted = false,
            repeatMonthly = false
        });

        // Assert
        foreign.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ListCurrentMonthAsync(user)).Single(e => e.Id == id).RepeatMonthly.Should().BeTrue();

        // Act
        HttpResponseMessage cleared = await user.PutAsJsonAsync($"/api/budget-estimations/{id}", new
        {
            description,
            budgetAmount = 700m,
            budgetCurrency = nameof(CurrencyType.UAH),
            capitalId = (int?)null,
            isCompleted = false,
            repeatMonthly = false
        });

        // Assert
        cleared.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ListCurrentMonthAsync(user)).Single(e => e.Id == id).RepeatMonthly.Should().BeFalse();
    }

    [Fact]
    public async Task Cancelled_IsExclusiveWithCompletedKeptByPartialUpdatesAndNotCopiedByTheJob()
    {
        // Arrange
        string userId = NewUserId("cancel");
        HttpClient user = ClientFor(userId);
        string description = $"Trip_{Guid.NewGuid().ToString("N")[..8]}";
        HttpResponseMessage created = await user.PostAsJsonAsync("/api/budget-estimations", new
        {
            description,
            budgetAmount = 500m,
            budgetCurrency = nameof(CurrencyType.UAH),
            capitalId = (int?)null,
            plannedFor = StartOfCurrentMonth().AddDays(4),
            repeatMonthly = true
        });
        int id = await created.Content.ReadFromJsonAsync<int>();
        (await ListCurrentMonthAsync(user)).Single(e => e.Id == id).IsCancelled.Should().BeFalse();
        (await BudgetTotalAsync(user)).Should().Be(500m);

        // Act
        HttpResponseMessage cancel = await PutAsync(user, id, description, completed: false, cancelled: true);

        // Assert
        cancel.StatusCode.Should().Be(HttpStatusCode.NoContent);
        BudgetEstimationResponse cancelled = (await ListCurrentMonthAsync(user)).Single(e => e.Id == id);
        cancelled.IsCancelled.Should().BeTrue();
        cancelled.IsCompleted.Should().BeFalse();
        (await BudgetTotalAsync(user)).Should().Be(0m, "an estimation that will not be completed is not part of the planned budget");

        // Act
        HttpResponseMessage both = await PutAsync(user, id, description, completed: true, cancelled: true);

        // Assert
        both.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await both.Content.ReadAsStringAsync()).Should().Contain("BudgetEstimation.CompletedAndCancelled");
        BudgetEstimationResponse unchanged = (await ListCurrentMonthAsync(user)).Single(e => e.Id == id);
        unchanged.IsCancelled.Should().BeTrue();
        unchanged.IsCompleted.Should().BeFalse();

        // Act
        HttpResponseMessage partial = await user.PutAsJsonAsync($"/api/budget-estimations/{id}", new
        {
            description,
            budgetAmount = 650m,
            budgetCurrency = nameof(CurrencyType.UAH),
            capitalId = (int?)null,
            isCompleted = false
        });

        // Assert
        partial.StatusCode.Should().Be(HttpStatusCode.NoContent);
        BudgetEstimationResponse kept = (await ListCurrentMonthAsync(user)).Single(e => e.Id == id);
        kept.BudgetAmount.Should().Be(650m);
        kept.IsCancelled.Should().BeTrue("an update that does not mention the flag must keep it");

        // Act
        HttpResponseMessage foreign = await PutAsync(ClientFor(NewUserId("other")), id, description, completed: false, cancelled: false);

        // Assert
        foreign.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ListCurrentMonthAsync(user)).Single(e => e.Id == id).IsCancelled.Should().BeTrue();

        // Act
        HttpResponseMessage complete = await user.PutAsJsonAsync($"/api/budget-estimations/{id}", new
        {
            description,
            budgetAmount = 650m,
            budgetCurrency = nameof(CurrencyType.UAH),
            capitalId = (int?)null,
            isCompleted = true
        });

        // Assert
        complete.StatusCode.Should().Be(HttpStatusCode.NoContent);
        BudgetEstimationResponse completed = (await ListCurrentMonthAsync(user)).Single(e => e.Id == id);
        completed.IsCompleted.Should().BeTrue();
        completed.IsCancelled.Should().BeFalse("completing an estimation clears the not-going-to-complete mark");
        (await BudgetTotalAsync(user)).Should().Be(650m);

        // Act
        await PutAsync(user, id, description, completed: false, cancelled: true);
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            BudgetEstimation stored = await db.BudgetEstimations.SingleAsync(e => e.Id == id);
            stored.PlannedFor = StartOfCurrentMonth().AddMonths(-1).AddDays(4);
            await db.SaveChangesAsync();
        }

        await RunRecurringJobAsync();

        // Assert
        using IServiceScope verify = CreateDbScope();
        DeedDbContext check = verify.ServiceProvider.GetRequiredService<DeedDbContext>();
        List<BudgetEstimation> chain = await check.BudgetEstimations.Where(e => e.CreatedBy == userId && e.Description == description).OrderBy(e => e.PlannedFor).ToListAsync();
        chain.Should().HaveCount(2);
        chain[0].IsCancelled.Should().BeTrue();
        chain[1].IsCancelled.Should().BeFalse("the copy for the new month starts open");
        chain[1].RepeatMonthly.Should().BeTrue();
    }

    private static async Task<decimal> BudgetTotalAsync(HttpClient client)
    {
        DateTimeOffset start = StartOfCurrentMonth();
        string from = Uri.EscapeDataString(start.UtcDateTime.ToString("O"));
        string to = Uri.EscapeDataString(start.AddMonths(1).UtcDateTime.ToString("O"));

        DashboardSummaryResponse? summary = await client.GetFromJsonAsync<DashboardSummaryResponse>($"/api/dashboard/summary?currency=UAH&periodStart={from}&periodEnd={to}");

        return summary!.TotalBudget;
    }

    private static Task<HttpResponseMessage> PutAsync(
        HttpClient client,
        int id,
        string description,
        bool completed,
        bool cancelled)
        => client.PutAsJsonAsync($"/api/budget-estimations/{id}", new
        {
            description,
            budgetAmount = 500m,
            budgetCurrency = nameof(CurrencyType.UAH),
            capitalId = (int?)null,
            isCompleted = completed,
            isCancelled = cancelled
        });

    [Fact]
    public async Task CreateEstimation_WithoutTheRepeatFlag_DoesNotRepeat()
    {
        // Arrange
        HttpClient user = ClientFor(NewUserId("plain"));

        // Act
        HttpResponseMessage created = await user.PostAsJsonAsync("/api/budget-estimations", new
        {
            description = $"Plain_{Guid.NewGuid().ToString("N")[..8]}",
            budgetAmount = 100m,
            budgetCurrency = nameof(CurrencyType.UAH),
            capitalId = (int?)null,
            plannedFor = StartOfCurrentMonth().AddDays(2)
        });

        // Assert
        int id = await created.Content.ReadFromJsonAsync<int>();
        (await ListCurrentMonthAsync(user)).Single(e => e.Id == id).RepeatMonthly.Should().BeFalse();
    }

    [Fact]
    public async Task RecurringJob_CopiesARepeatingEstimationIntoTheCurrentMonthOnceAndMovesTheFlag()
    {
        // Arrange
        string userId = NewUserId("recurring");
        HttpClient user = ClientFor(userId);
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m);
        DateTimeOffset previousMonth = StartOfCurrentMonth().AddMonths(-1);
        string suffix = Guid.NewGuid().ToString("N")[..8];
        int repeating = await SeedEstimationAsync(userId, $"Repeat_{suffix}", previousMonth.AddDays(9).AddHours(12), repeat: true, capitalId: capitalId, completed: true);
        int plain = await SeedEstimationAsync(userId, $"Plain_{suffix}", previousMonth.AddDays(9), repeat: false);
        int alreadyThere = await SeedEstimationAsync(userId, $"Current_{suffix}", StartOfCurrentMonth().AddMinutes(1), repeat: true);
        int removed = await SeedEstimationAsync(userId, $"Removed_{suffix}", previousMonth.AddDays(9), repeat: true, deleted: true);

        // Act
        int createdFirst = await RunRecurringJobAsync();

        // Assert
        createdFirst.Should().BeGreaterThanOrEqualTo(1);
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            List<BudgetEstimation> copies = await db.BudgetEstimations.Where(e => e.CreatedBy == userId && e.Description == $"Repeat_{suffix}").OrderBy(e => e.PlannedFor).ToListAsync();
            copies.Should().HaveCount(2);
            copies[0].Id.Should().Be(repeating);
            copies[0].RepeatMonthly.Should().BeFalse("the flag moves to the newest copy");
            copies[0].IsDeleted.Should().BeFalse();
            copies[1].RepeatMonthly.Should().BeTrue();
            copies[1].IsCompleted.Should().BeFalse();
            copies[1].BudgetAmount.Should().Be(500m);
            copies[1].CapitalId.Should().Be(capitalId);
            copies[1].PlannedFor.Should().Be(StartOfCurrentMonth().AddDays(9).AddHours(12));
            copies[1].CreatedBy.Should().Be(userId);
            (await db.BudgetEstimations.CountAsync(e => e.CreatedBy == userId && e.Description == $"Plain_{suffix}")).Should().Be(1);
            (await db.BudgetEstimations.CountAsync(e => e.CreatedBy == userId && e.Description == $"Current_{suffix}")).Should().Be(1);
            (await db.BudgetEstimations.IgnoreQueryFilters().CountAsync(e => e.CreatedBy == userId && e.Description == $"Removed_{suffix}")).Should().Be(1);
            (await db.BudgetEstimations.SingleAsync(e => e.Id == alreadyThere)).RepeatMonthly.Should().BeTrue();
            (await db.BudgetEstimations.SingleAsync(e => e.Id == plain)).RepeatMonthly.Should().BeFalse();
            (await db.BudgetEstimations.IgnoreQueryFilters().SingleAsync(e => e.Id == removed)).RepeatMonthly.Should().BeTrue();
        }

        (await ListCurrentMonthAsync(user)).Should().Contain(e => e.Description == $"Repeat_{suffix}" && e.RepeatMonthly && !e.IsCompleted);

        // Act
        await RunRecurringJobAsync();

        // Assert
        using IServiceScope again = CreateDbScope();
        DeedDbContext verify = again.ServiceProvider.GetRequiredService<DeedDbContext>();
        (await verify.BudgetEstimations.CountAsync(e => e.CreatedBy == userId && e.Description == $"Repeat_{suffix}")).Should().Be(2, "a second run must not create another copy");
    }

    [Fact]
    public async Task DeleteEstimation_ReturnsSuccess()
    {
        int id = await CreateEstimationAsync();

        HttpResponseMessage response = await Client.DeleteAsync($"/api/budget-estimations/{id}");

        response.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.NoContent);
    }
}
