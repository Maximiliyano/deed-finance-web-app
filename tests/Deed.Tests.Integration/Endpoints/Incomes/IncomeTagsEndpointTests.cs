using System.Net;
using System.Net.Http.Json;
using Deed.Domain.Entities;
using Deed.Infrastructure.Persistence;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Deed.Tests.Integration.Endpoints.Incomes;

public sealed class IncomeTagsEndpointTests(DeedApiFactory factory)
    : IntegrationTest(factory, "api/incomes")
{
    private static async Task<int> CreateIncomeCategoryAsync(HttpClient client)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/categories", new
        {
            name = $"Cat_{Guid.NewGuid().ToString("N")[..8]}",
            type = 2
        });
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<int>();
    }

    private static async Task<HttpResponseMessage> PostIncomeAsync(
        HttpClient client,
        int capitalId,
        int categoryId,
        decimal amount,
        params string[] tags)
        => await client.PostAsJsonAsync("/api/incomes", new
        {
            capitalId,
            categoryId,
            amount,
            paymentDate = "2026-01-10T10:00:00+00:00",
            purpose = "Salary",
            tags
        });

    [Fact]
    public async Task Create_WithTags_ReusesAnExistingTagAndStoresNewOnesOnce()
    {
        // Arrange
        string shared = $"Pay{Guid.NewGuid().ToString("N")[..10]}";
        string fresh = $"Bonus{Guid.NewGuid().ToString("N")[..10]}";
        HttpClient client = ClientFor(NewUserId("incometags"));
        int capitalId = await ApiHelpers.CreateCapitalAsync(client, "UAH", 100m);
        int categoryId = await CreateIncomeCategoryAsync(client);

        // Act
        HttpResponseMessage first = await PostIncomeAsync(client, capitalId, categoryId, 50m, shared);
        HttpResponseMessage second = await PostIncomeAsync(client, capitalId, categoryId, 70m, shared.ToUpperInvariant(), fresh, fresh.ToLowerInvariant());

        // Assert
        first.StatusCode.Should().Be(HttpStatusCode.OK);
        second.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.GetCapitalAsync(client, capitalId)).Balance.Should().Be(220m);

        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();

        List<Tag> sharedTags = await db.Tags.Where(t => t.Name.ToUpper() == shared.ToUpper()).ToListAsync();
        sharedTags.Should().ContainSingle();
        (await db.IncomeTags.CountAsync(l => l.TagId == sharedTags[0].Id && l.Income.CapitalId == capitalId)).Should().Be(2);

        List<Tag> freshTags = await db.Tags.Where(t => t.Name.ToUpper() == fresh.ToUpper()).ToListAsync();
        freshTags.Should().ContainSingle();
        (await db.IncomeTags.CountAsync(l => l.TagId == freshTags[0].Id && l.Income.CapitalId == capitalId)).Should().Be(1);
        (await db.IncomeTags.CountAsync(l => l.Income.CapitalId == capitalId)).Should().Be(3);
    }

    [Fact]
    public async Task Create_ForAnUnknownCapital_IsRejectedAndStoresNoTagsOrBalanceChange()
    {
        // Arrange
        string tag = $"Ghost{Guid.NewGuid().ToString("N")[..10]}";
        HttpClient client = ClientFor(NewUserId("incometagsfail"));
        int capitalId = await ApiHelpers.CreateCapitalAsync(client, "UAH", 100m);
        int categoryId = await CreateIncomeCategoryAsync(client);

        // Act
        HttpResponseMessage response = await PostIncomeAsync(client, int.MaxValue, categoryId, 50m, tag);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ApiHelpers.GetCapitalAsync(client, capitalId)).Balance.Should().Be(100m);

        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        (await db.Tags.CountAsync(t => t.Name.ToUpper() == tag.ToUpper())).Should().Be(0);
    }
}
