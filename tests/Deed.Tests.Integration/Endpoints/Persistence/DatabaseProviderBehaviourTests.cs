using System.Net;
using System.Net.Http.Json;
using Deed.Application.Capitals.Responses;
using Deed.Domain.Entities;
using Deed.Infrastructure.Persistence;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Deed.Tests.Integration.Endpoints.Persistence;

public sealed class DatabaseProviderBehaviourTests(DeedApiFactory factory)
    : IntegrationTest(factory, "api/capitals")
{
    private static async Task<List<string>> SearchCapitalNamesAsync(
        HttpClient client,
        string term)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/capitals/all", new
        {
            searchTerm = term,
            sortBy = "name",
            sortDirection = "asc",
            filterBy = (string?)null
        });

        if (response.StatusCode == HttpStatusCode.NoContent)
        {
            return [];
        }

        response.EnsureSuccessStatusCode();

        List<CapitalResponse> capitals = await response.Content.ReadFromJsonAsync<List<CapitalResponse>>() ?? [];

        return [.. capitals.Select(c => c.Name)];
    }

    private static async Task<int> CreateCategoryAsync(HttpClient client)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/categories", new
        {
            name = $"Cat_{Guid.NewGuid().ToString("N")[..8]}",
            type = 1
        });
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<int>();
    }

    private static async Task<HttpResponseMessage> PostExpenseAsync(
        HttpClient client,
        int capitalId,
        int categoryId,
        string paymentDate,
        params string[] tagNames)
        => await client.PostAsJsonAsync("/api/expenses", new
        {
            capitalId,
            categoryId,
            amount = 100m,
            paymentDate,
            purpose = "Provider check",
            tagNames
        });

    [Fact]
    public async Task CapitalSearch_TreatsWildcardsLiterallyAndIgnoresCase()
    {
        // Arrange
        HttpClient client = ClientFor(NewUserId("search"));
        await ApiHelpers.CreateCapitalAsync(client, "UAH", 1m, "Save_Fund");
        await ApiHelpers.CreateCapitalAsync(client, "UAH", 1m, "SaveXFund");
        await ApiHelpers.CreateCapitalAsync(client, "UAH", 1m, "100% Cash");
        await ApiHelpers.CreateCapitalAsync(client, "UAH", 1m, "cash box");

        // Act
        List<string> underscore = await SearchCapitalNamesAsync(client, "_");
        List<string> percent = await SearchCapitalNamesAsync(client, "%");
        List<string> mixedCase = await SearchCapitalNamesAsync(client, "CaSh");
        List<string> none = await SearchCapitalNamesAsync(client, "zzz-not-there");

        // Assert
        underscore.Should().Equal("Save_Fund");
        percent.Should().Equal("100% Cash");
        mixedCase.Should().BeEquivalentTo("100% Cash", "cash box");
        none.Should().BeEmpty();
    }

    [Fact]
    public async Task Tags_DifferingOnlyInCase_ShareOneTagRowAndBothExpensesAreLinked()
    {
        // Arrange
        string name = $"Food{Guid.NewGuid().ToString("N")[..10]}";
        HttpClient client = ClientFor(NewUserId("tags"));
        int capitalId = await ApiHelpers.CreateCapitalAsync(client, "UAH", 1000m);
        int categoryId = await CreateCategoryAsync(client);

        // Act
        HttpResponseMessage first = await PostExpenseAsync(client, capitalId, categoryId, "2026-01-10T10:00:00+00:00", name);
        HttpResponseMessage second = await PostExpenseAsync(client, capitalId, categoryId, "2026-01-11T10:00:00+00:00", name.ToUpperInvariant(), name.ToLowerInvariant());

        // Assert
        first.StatusCode.Should().Be(HttpStatusCode.OK);
        second.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.GetCapitalAsync(client, capitalId)).Balance.Should().Be(800m);

        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();

        List<Tag> tags = await db.Tags.Where(t => t.Name.ToUpper() == name.ToUpper()).ToListAsync();
        tags.Should().ContainSingle();

        int links = await db.ExpenseTags
            .Where(l => l.TagId == tags[0].Id && l.Expense.CapitalId == capitalId)
            .CountAsync();
        links.Should().Be(2);
    }

    [Fact]
    public async Task TagNames_DifferingOnlyInCase_AreRejectedByTheDatabase()
    {
        // Arrange
        string name = $"Rent{Guid.NewGuid().ToString("N")[..10]}";

        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        db.Tags.Add(new Tag { Name = name.ToLowerInvariant() });
        await db.SaveChangesAsync();

        // Act
        db.Tags.Add(new Tag { Name = name.ToUpperInvariant() });
        Func<Task> act = () => db.SaveChangesAsync();

        // Assert
        await act.Should().ThrowAsync<DbUpdateException>();
        db.ChangeTracker.Clear();
        (await db.Tags.CountAsync(t => t.Name.ToUpper() == name.ToUpper())).Should().Be(1);
    }

    [Fact]
    public async Task PaymentDate_WithAnOffset_IsStoredAsTheSameInstant()
    {
        // Arrange
        HttpClient client = ClientFor(NewUserId("offset"));
        int capitalId = await ApiHelpers.CreateCapitalAsync(client, "UAH", 1000m);
        int categoryId = await CreateCategoryAsync(client);

        // Act
        HttpResponseMessage response = await PostExpenseAsync(client, capitalId, categoryId, "2026-07-01T12:30:00+03:00");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.GetCapitalAsync(client, capitalId)).Balance.Should().Be(900m);

        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        Expense stored = await db.Expenses.SingleAsync(e => e.CapitalId == capitalId);

        stored.PaymentDate.UtcDateTime.Should().Be(new DateTime(2026, 7, 1, 9, 30, 0, DateTimeKind.Utc));
    }

    [Fact]
    public async Task CapitalRowVersion_ChangesOnEveryUpdateAndRejectsStaleWrites()
    {
        // Arrange
        HttpClient client = ClientFor(NewUserId("rowversion"));
        int capitalId = await ApiHelpers.CreateCapitalAsync(client, "UAH", 100m);

        using IServiceScope first = CreateDbScope();
        using IServiceScope second = CreateDbScope();
        DeedDbContext firstDb = first.ServiceProvider.GetRequiredService<DeedDbContext>();
        DeedDbContext secondDb = second.ServiceProvider.GetRequiredService<DeedDbContext>();

        Capital firstCopy = await firstDb.Capitals.SingleAsync(c => c.Id == capitalId);
        Capital secondCopy = await secondDb.Capitals.SingleAsync(c => c.Id == capitalId);
        byte[]? initialVersion = firstCopy.RowVersion;

        // Act
        firstCopy.Balance += 10m;
        await firstDb.SaveChangesAsync();
        byte[]? versionAfterFirstWrite = firstCopy.RowVersion;

        secondCopy.Balance += 20m;
        Func<Task> staleWrite = () => secondDb.SaveChangesAsync();

        // Assert
        initialVersion.Should().NotBeNullOrEmpty();
        versionAfterFirstWrite.Should().NotBeNullOrEmpty();
        versionAfterFirstWrite.Should().NotEqual(initialVersion);
        await staleWrite.Should().ThrowAsync<DbUpdateConcurrencyException>();
        (await ApiHelpers.GetCapitalAsync(client, capitalId)).Balance.Should().Be(110m);
    }

    [Fact]
    public async Task DeletedCapital_StaysInTheDatabaseButLeavesTheList()
    {
        // Arrange
        HttpClient client = ClientFor(NewUserId("softdelete"));
        int capitalId = await ApiHelpers.CreateCapitalAsync(client, "UAH", 50m, "To remove");
        (await ApiHelpers.ListCapitalsAsync(client)).Should().ContainSingle(c => c.Id == capitalId);

        // Act
        HttpResponseMessage response = await client.DeleteAsync($"/api/capitals/{capitalId}");

        // Assert
        response.IsSuccessStatusCode.Should().BeTrue();
        (await ApiHelpers.ListCapitalsAsync(client)).Should().NotContain(c => c.Id == capitalId);

        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        Capital stored = await db.Capitals.IgnoreQueryFilters().SingleAsync(c => c.Id == capitalId);

        stored.IsDeleted.Should().BeTrue();
        stored.DeletedAt.Should().NotBeNull();
        stored.Balance.Should().Be(50m);
    }
}
