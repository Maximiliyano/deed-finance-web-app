using System.Net;
using System.Net.Http.Json;
using Deed.Application.BudgetEstimations.Responses;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Infrastructure.Persistence;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Deed.Tests.Integration.Endpoints.Goals;

public sealed class GoalEstimationRecalculationTests(DeedApiFactory factory) : IntegrationTest(factory, "api/goals")
{
    private static DateTimeOffset MonthStart(int offset)
    {
        DateTime now = DateTime.UtcNow;

        return new DateTimeOffset(now.Year, now.Month, 1, 0, 0, 0, TimeSpan.Zero).AddMonths(offset);
    }

    private static async Task<int> CreateGoalAsync(
        HttpClient client,
        string title,
        decimal target,
        decimal current,
        DateTimeOffset? deadline)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/goals", new
        {
            title,
            targetAmount = target,
            currency = nameof(CurrencyType.UAH),
            currentAmount = current,
            deadline,
            note = (string?)null
        });
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<int>();
    }

    private static async Task<HttpResponseMessage> UpdateGoalAsync(
        HttpClient client,
        int id,
        string title,
        decimal target,
        decimal current,
        DateTimeOffset? deadline,
        bool completed = false)
        => await client.PutAsJsonAsync($"/api/goals/{id}", new
        {
            title,
            targetAmount = target,
            currency = nameof(CurrencyType.UAH),
            currentAmount = current,
            deadline,
            note = (string?)null,
            isCompleted = completed
        });

    private static async Task<int> CreateEstimationAsync(
        HttpClient client,
        string description,
        DateTimeOffset plannedFor,
        decimal amount,
        int? goalId)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/budget-estimations", new
        {
            description,
            budgetAmount = amount,
            budgetCurrency = nameof(CurrencyType.UAH),
            capitalId = (int?)null,
            plannedFor,
            goalId
        });
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<int>();
    }

    private static async Task CompleteEstimationAsync(
        HttpClient client,
        int id,
        string description,
        decimal amount)
    {
        HttpResponseMessage response = await client.PutAsJsonAsync($"/api/budget-estimations/{id}", new
        {
            description,
            budgetAmount = amount,
            budgetCurrency = nameof(CurrencyType.UAH),
            capitalId = (int?)null,
            isCompleted = true
        });
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    private static async Task<List<BudgetEstimationResponse>> ListAllAsync(HttpClient client)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/budget-estimations/all", new
        {
            periodStart = new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero),
            periodEnd = new DateTimeOffset(2100, 1, 1, 0, 0, 0, TimeSpan.Zero)
        });
        response.EnsureSuccessStatusCode();

        return (await response.Content.ReadFromJsonAsync<List<BudgetEstimationResponse>>())!
            .OrderBy(e => e.PlannedFor)
            .ToList();
    }

    [Fact]
    public async Task UpdateGoal_MovingTheDeadlineAndBalance_RecalculatesAddsAndRemovesTheLinkedEstimations()
    {
        // Arrange
        string userId = NewUserId("goalplan");
        HttpClient user = ClientFor(userId);
        string title = $"Goal_{Guid.NewGuid().ToString("N")[..8]}";
        string description = $"Goal: {title}";
        int goalId = await CreateGoalAsync(user, title, 3000m, 0m, MonthStart(1).AddDays(19));
        int first = await CreateEstimationAsync(user, description, MonthStart(0).AddDays(9).AddHours(8), 1500m, goalId);
        int second = await CreateEstimationAsync(user, description, MonthStart(1).AddDays(9).AddHours(8), 1500m, goalId);

        // Assert
        List<BudgetEstimationResponse> created = await ListAllAsync(user);
        created.Should().HaveCount(2);
        created.Should().OnlyContain(e => e.GoalId == goalId, "the link to the goal is stored and returned");

        // Act
        HttpResponseMessage extended = await UpdateGoalAsync(user, goalId, title, 3000m, 600m, MonthStart(3).AddDays(19));

        // Assert
        extended.StatusCode.Should().Be(HttpStatusCode.NoContent);
        List<BudgetEstimationResponse> afterExtend = await ListAllAsync(user);
        afterExtend.Should().HaveCount(4);
        afterExtend.Select(e => e.BudgetAmount).Should().OnlyContain(amount => amount == 600m, "2400 left over 4 months");
        afterExtend.Select(e => e.PlannedFor.UtcDateTime.Month).Should().Equal(
            Enumerable.Range(0, 4).Select(i => MonthStart(i).Month));
        afterExtend.Should().OnlyContain(e => e.GoalId == goalId && e.Description == description && e.BudgetCurrency == nameof(CurrencyType.UAH));
        afterExtend.Select(e => e.Id).Should().Contain(new[] { first, second });
        afterExtend[2].PlannedFor.Should().Be(MonthStart(2).AddDays(9).AddHours(8));
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            (await db.BudgetEstimations.CountAsync(e => e.GoalId == goalId && e.CreatedBy == userId)).Should().Be(4);
        }

        // Act
        HttpResponseMessage shortened = await UpdateGoalAsync(user, goalId, title, 3000m, 1000m, MonthStart(1).AddDays(19));

        // Assert
        shortened.StatusCode.Should().Be(HttpStatusCode.NoContent);
        List<BudgetEstimationResponse> afterShorten = await ListAllAsync(user);
        afterShorten.Should().HaveCount(2);
        afterShorten.Select(e => e.Id).Should().Equal(first, second);
        afterShorten.Select(e => e.BudgetAmount).Should().OnlyContain(amount => amount == 1000m, "2000 left over 2 months");
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            List<BudgetEstimation> all = await db.BudgetEstimations.IgnoreQueryFilters().Where(e => e.GoalId == goalId && e.CreatedBy == userId).ToListAsync();
            all.Should().HaveCount(4);
            all.Count(e => e.IsDeleted).Should().Be(2, "the months after the new deadline are soft deleted");
        }
    }

    [Fact]
    public async Task UpdateGoal_LeavesCompletedPastUnlinkedAndForeignEstimationsAlone()
    {
        // Arrange
        string userId = NewUserId("goalskip");
        HttpClient user = ClientFor(userId);
        HttpClient other = ClientFor(NewUserId("goalother"));
        string title = $"Goal_{Guid.NewGuid().ToString("N")[..8]}";
        string description = $"Goal: {title}";
        int goalId = await CreateGoalAsync(user, title, 1200m, 0m, MonthStart(1).AddDays(19));
        int open = await CreateEstimationAsync(user, description, MonthStart(0).AddDays(9).AddHours(8), 1m, goalId);
        int completed = await CreateEstimationAsync(user, description, MonthStart(0).AddDays(10).AddHours(8), 77m, goalId);
        await CompleteEstimationAsync(user, completed, description, 77m);
        int past = await CreateEstimationAsync(user, description, MonthStart(-1).AddDays(9).AddHours(8), 88m, goalId);
        int unlinked = await CreateEstimationAsync(user, description, MonthStart(0).AddDays(11).AddHours(8), 55m, null);
        int foreign = await CreateEstimationAsync(other, description, MonthStart(0).AddDays(9).AddHours(8), 66m, goalId);

        // Act
        HttpResponseMessage response = await UpdateGoalAsync(user, goalId, title, 1200m, 0m, MonthStart(2).AddDays(19));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        List<BudgetEstimationResponse> mine = await ListAllAsync(user);
        mine.Single(e => e.Id == open).BudgetAmount.Should().Be(400m, "1200 left over the current month and the next two");
        mine.Single(e => e.Id == completed).BudgetAmount.Should().Be(77m);
        mine.Single(e => e.Id == completed).IsCompleted.Should().BeTrue();
        mine.Single(e => e.Id == past).BudgetAmount.Should().Be(88m);
        mine.Single(e => e.Id == unlinked).BudgetAmount.Should().Be(55m);
        mine.Where(e => e.GoalId == goalId && !e.IsCompleted && e.Id != past).Select(e => e.BudgetAmount)
            .Should().Equal(400m, 400m, 400m);
        mine.Should().HaveCount(6);
        (await ListAllAsync(other)).Single(e => e.Id == foreign).BudgetAmount.Should().Be(66m);
    }

    [Fact]
    public async Task UpdateGoal_WithoutAChangeToThePlan_DoesNotTouchTheEstimations()
    {
        // Arrange
        string userId = NewUserId("goalnoop");
        HttpClient user = ClientFor(userId);
        string title = $"Goal_{Guid.NewGuid().ToString("N")[..8]}";
        int goalId = await CreateGoalAsync(user, title, 1000m, 0m, MonthStart(1).AddDays(19));
        int estimation = await CreateEstimationAsync(user, $"Goal: {title}", MonthStart(0).AddDays(9).AddHours(8), 123m, goalId);

        // Act
        HttpResponseMessage renamed = await UpdateGoalAsync(user, goalId, $"{title} v2", 1000m, 0m, MonthStart(1).AddDays(19));

        // Assert
        renamed.StatusCode.Should().Be(HttpStatusCode.NoContent);
        List<BudgetEstimationResponse> list = await ListAllAsync(user);
        list.Should().ContainSingle();
        list[0].Id.Should().Be(estimation);
        list[0].BudgetAmount.Should().Be(123m);
    }

    [Fact]
    public async Task UpdateGoal_WithoutADeadlineOrWhenCompleted_KeepsTheEstimationsAsTheyAre()
    {
        // Arrange
        string userId = NewUserId("goalfree");
        HttpClient user = ClientFor(userId);
        string title = $"Goal_{Guid.NewGuid().ToString("N")[..8]}";
        int goalId = await CreateGoalAsync(user, title, 1000m, 0m, MonthStart(1).AddDays(19));
        int estimation = await CreateEstimationAsync(user, $"Goal: {title}", MonthStart(0).AddDays(9).AddHours(8), 123m, goalId);

        // Act
        HttpResponseMessage noDeadline = await UpdateGoalAsync(user, goalId, title, 5000m, 0m, null);

        // Assert
        noDeadline.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ListAllAsync(user)).Single(e => e.Id == estimation).BudgetAmount.Should().Be(123m);

        // Act
        HttpResponseMessage completed = await UpdateGoalAsync(user, goalId, title, 5000m, 5000m, MonthStart(3).AddDays(19), completed: true);

        // Assert
        completed.StatusCode.Should().Be(HttpStatusCode.NoContent);
        List<BudgetEstimationResponse> list = await ListAllAsync(user);
        list.Should().ContainSingle();
        list[0].BudgetAmount.Should().Be(123m);
    }

    [Fact]
    public async Task UpdateGoal_ForAnotherUsersGoal_ReturnsNotFoundAndChangesNothing()
    {
        // Arrange
        string userId = NewUserId("goalowner");
        HttpClient owner = ClientFor(userId);
        string title = $"Goal_{Guid.NewGuid().ToString("N")[..8]}";
        int goalId = await CreateGoalAsync(owner, title, 1000m, 0m, MonthStart(1).AddDays(19));
        int estimation = await CreateEstimationAsync(owner, $"Goal: {title}", MonthStart(0).AddDays(9).AddHours(8), 123m, goalId);

        // Act
        HttpResponseMessage response = await UpdateGoalAsync(ClientFor(NewUserId("goalthief")), goalId, title, 9000m, 0m, MonthStart(5).AddDays(19));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        List<BudgetEstimationResponse> list = await ListAllAsync(owner);
        list.Should().ContainSingle();
        list[0].Id.Should().Be(estimation);
        list[0].BudgetAmount.Should().Be(123m);
    }
}
