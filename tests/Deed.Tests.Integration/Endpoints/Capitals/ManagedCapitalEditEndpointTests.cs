using System.Net;
using System.Net.Http.Json;
using Deed.Application.Capitals.Responses;
using Deed.Infrastructure.Persistence;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Deed.Tests.Integration.Endpoints.Capitals;

public sealed class ManagedCapitalEditEndpointTests(DeedApiFactory factory)
    : IntegrationTest(factory, "api/capitals")
{
    [Fact]
    public async Task ManagedCapital_EveryFieldIsLockedAndARejectedCallChangesNothing()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int managed = await CreateManagedCapitalAsync(user, userId, 850m);

        // Act
        HttpResponseMessage name = await user.PutAsJsonAsync($"/api/capitals/{managed}", new { name = "Renamed" });
        HttpResponseMessage balance = await user.PutAsJsonAsync($"/api/capitals/{managed}", new { balance = 1m });
        HttpResponseMessage currency = await user.PutAsJsonAsync($"/api/capitals/{managed}", new { currency = "USD" });
        HttpResponseMessage flags = await user.PutAsJsonAsync($"/api/capitals/{managed}", new { includeInTotal = false, onlyForSavings = true });
        HttpResponseMessage include = await PatchAsync(user, $"/api/capitals/{managed}/include-in-total", false);
        HttpResponseMessage savings = await PatchAsync(user, $"/api/capitals/{managed}/savings-only", true);
        HttpResponseMessage delete = await user.DeleteAsync($"/api/capitals/{managed}");

        // Assert
        foreach (HttpResponseMessage response in new[] { name, balance, currency, flags, include, savings, delete })
        {
            response.IsSuccessStatusCode.Should().BeFalse();
            (await response.Content.ReadAsStringAsync()).Should().Contain("Capital.Managed");
        }

        CapitalResponse unchanged = await ApiHelpers.GetCapitalAsync(user, managed);
        unchanged.Name.Should().StartWith("Bank ");
        unchanged.Balance.Should().Be(850m);
        unchanged.Currency.Should().Be("UAH");
        unchanged.IncludeInTotal.Should().BeTrue();
        unchanged.OnlyForSavings.Should().BeFalse();
        unchanged.IsManaged.Should().BeTrue();
    }

    [Fact]
    public async Task ManagedCapital_OtherUsersCannotTouchItAndAManualCapitalStaysEditable()
    {
        // Arrange
        string aliceId = NewUserId("alice");
        HttpClient alice = ClientFor(aliceId);
        HttpClient bob = ClientFor(NewUserId("bob"));
        int managed = await CreateManagedCapitalAsync(alice, aliceId, 850m);
        int manual = await ApiHelpers.CreateCapitalAsync(alice, "UAH", 300m, "Wallet");

        // Act
        HttpResponseMessage foreign = await bob.PutAsJsonAsync($"/api/capitals/{managed}", new { name = "Hacked" });
        HttpResponseMessage own = await alice.PutAsJsonAsync($"/api/capitals/{manual}", new { name = "Pocket", balance = 320m, includeInTotal = false });
        HttpResponseMessage toggle = await PatchAsync(alice, $"/api/capitals/{manual}/savings-only", true);

        // Assert
        foreign.StatusCode.Should().Be(HttpStatusCode.NotFound);
        own.IsSuccessStatusCode.Should().BeTrue();
        toggle.IsSuccessStatusCode.Should().BeTrue();
        (await ApiHelpers.GetCapitalAsync(alice, managed)).Name.Should().StartWith("Bank ");
        CapitalResponse edited = await ApiHelpers.GetCapitalAsync(alice, manual);
        edited.Name.Should().Be("Pocket");
        edited.Balance.Should().Be(320m);
        edited.IncludeInTotal.Should().BeFalse();
        edited.OnlyForSavings.Should().BeTrue();
    }

    private static Task<HttpResponseMessage> PatchAsync(
        HttpClient client,
        string url,
        bool value)
        => client.SendAsync(new HttpRequestMessage(HttpMethod.Patch, url) { Content = JsonContent.Create(value) });

    private async Task<int> CreateManagedCapitalAsync(
        HttpClient user,
        string userId,
        decimal balance)
    {
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", balance, $"Bank {Guid.NewGuid():N}"[..14]);

        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        (await db.Capitals.SingleAsync(c => c.Id == capitalId && c.CreatedBy == userId)).IsManaged = true;
        await db.SaveChangesAsync();

        return capitalId;
    }
}
