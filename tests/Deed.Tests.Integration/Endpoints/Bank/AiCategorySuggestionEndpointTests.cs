using System.Net;
using System.Net.Http.Json;
using Deed.Application.Abstractions.Settings;
using Deed.Application.BankNotifications.Ai;
using Deed.Application.BankNotifications.Responses;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Infrastructure.Persistence;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Deed.Tests.Integration.Endpoints.Bank;

public sealed class AiCategorySuggestionEndpointTests(DeedApiFactory factory)
    : IntegrationTest(factory, "api/bank-notifications")
{
    private readonly DeedApiFactory _factory = factory;

    [Fact]
    public async Task OnlyTheUserWhoOptedIn_GetsASuggestionAndItIsNeverApplied()
    {
        // Arrange
        string optedId = NewUserId("opted");
        string otherId = NewUserId("other");
        string category = await FirstExpenseCategoryNameAsync();
        FakeClassifier fake = new(_ => category);
        HttpClient opted = AiClient(optedId, fake);
        HttpClient other = AiClient(otherId, fake);
        int optedRow = await SeedPendingRowAsync(optedId);
        int otherRow = await SeedPendingRowAsync(otherId);

        // Act
        HttpResponseMessage before = await opted.GetAsync("/api/bank-notifications");

        // Assert
        before.StatusCode.Should().Be(HttpStatusCode.OK);
        BankNotificationResponse untouched = await ReadRowAsync(before, optedRow);
        untouched.SuggestedCategoryId.Should().BeNull();
        untouched.SuggestedByAi.Should().BeFalse();
        fake.Calls.Should().Be(0);

        // Act
        await SetOptInAsync(opted, true);
        BankNotificationResponse suggested = await ReadRowAsync(await opted.GetAsync("/api/bank-notifications"), optedRow);
        BankNotificationResponse stranger = await ReadRowAsync(await other.GetAsync("/api/bank-notifications"), otherRow);

        // Assert
        suggested.SuggestedCategoryName.Should().Be(category);
        suggested.SuggestedCategoryId.Should().BeGreaterThan(0);
        suggested.SuggestedByAi.Should().BeTrue();
        suggested.ImportStatus.Should().Be("Pending");
        stranger.SuggestedCategoryId.Should().BeNull();
        fake.Calls.Should().BeGreaterThan(0);
        fake.Requests.Should().OnlyContain(r => r.Counterparty == "Zxqv Holdings" && r.Outgoing && r.Categories.Contains(category));
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            (await db.BankNotifications.SingleAsync(n => n.Id == optedRow)).ImportStatus.Should().Be(BankImportStatus.Pending);
            (await db.Expenses.CountAsync(e => e.CreatedBy == optedId)).Should().Be(0);
        }

        // Act
        await SetOptInAsync(opted, false);
        BankNotificationResponse off = await ReadRowAsync(await opted.GetAsync("/api/bank-notifications"), optedRow);

        // Assert
        off.SuggestedCategoryId.Should().BeNull();
        off.SuggestedByAi.Should().BeFalse();
    }

    [Fact]
    public async Task TheOptInIsStoredWithTheSettings()
    {
        // Arrange
        string userId = NewUserId("settings");
        HttpClient user = AiClient(userId, new FakeClassifier(_ => null));

        // Act
        await SetOptInAsync(user, true);

        // Assert
        using (IServiceScope scope = CreateDbScope())
        {
            (await scope.ServiceProvider.GetRequiredService<DeedDbContext>().UserSettings.SingleAsync(s => s.CreatedBy == userId)).AiCategorySuggestionsEnabled.Should().BeTrue();
        }

        (await user.GetFromJsonAsync<System.Text.Json.JsonElement>("/api/user-settings")).GetProperty("aiCategorySuggestionsEnabled").GetBoolean().Should().BeTrue();

        // Act
        await SetOptInAsync(user, false);

        // Assert
        using IServiceScope check = CreateDbScope();
        (await check.ServiceProvider.GetRequiredService<DeedDbContext>().UserSettings.SingleAsync(s => s.CreatedBy == userId)).AiCategorySuggestionsEnabled.Should().BeFalse();
    }

    [Fact]
    public async Task ClassifierSaysNoneOrFails_TheListStillLoadsWithoutASuggestion()
    {
        // Arrange
        string userId = NewUserId("quiet");
        FakeClassifier none = new(_ => null);
        HttpClient user = AiClient(userId, none);
        int row = await SeedPendingRowAsync(userId);
        await SetOptInAsync(user, true);

        // Act
        HttpResponseMessage noneResponse = await user.GetAsync("/api/bank-notifications");

        // Assert
        (await ReadRowAsync(noneResponse, row)).SuggestedCategoryId.Should().BeNull();
        none.Calls.Should().BeGreaterThan(0);

        // Act
        HttpClient failing = AiClient(userId, new FakeClassifier(_ => throw new HttpRequestException("503")));
        HttpResponseMessage failedResponse = await failing.GetAsync("/api/bank-notifications");

        // Assert
        failedResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ReadRowAsync(failedResponse, row)).SuggestedByAi.Should().BeFalse();
    }

    [Fact]
    public async Task PersonToPersonTransfers_AreNeverSentToTheClassifier()
    {
        // Arrange
        string userId = NewUserId("p2p");
        FakeClassifier fake = new(_ => "x");
        HttpClient user = AiClient(userId, fake);
        int row = await SeedPendingRowAsync(userId, BankTransactionType.Transfer);
        await SetOptInAsync(user, true);

        // Act
        BankNotificationResponse item = await ReadRowAsync(await user.GetAsync("/api/bank-notifications"), row);

        // Assert
        item.SuggestedCategoryId.Should().BeNull();
        fake.Calls.Should().Be(0);
    }

    private HttpClient AiClient(
        string userId,
        ICategoryClassifier classifier)
    {
        HttpClient client = _factory
            .WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            {
                services.AddSingleton(Options.Create(new AnthropicSettings
                {
                    Enabled = true,
                    ApiKey = "test-key",
                    BaseUrl = "https://api.example.test",
                    Model = "test-model",
                    TimeoutSeconds = 5,
                    MaxCallsPerRequest = 5
                }));
                services.AddSingleton<ICategoryClassifier>(classifier);
            }))
            .CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, userId);

        return client;
    }

    private static async Task SetOptInAsync(
        HttpClient client,
        bool enabled)
    {
        HttpResponseMessage response = await client.PutAsJsonAsync("/api/user-settings", new
        {
            currency = "UAH",
            balanceReminderEnabled = false,
            expenseReminderEnabled = false,
            debtReminderEnabled = false,
            emailNotificationsEnabled = false,
            aiCategorySuggestionsEnabled = enabled
        });

        response.IsSuccessStatusCode.Should().BeTrue();
    }

    private static async Task<BankNotificationResponse> ReadRowAsync(
        HttpResponseMessage response,
        int id)
    {
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        BankNotificationsResponse body = (await response.Content.ReadFromJsonAsync<BankNotificationsResponse>())!;

        return body.Items.Single(i => i.Id == id);
    }

    private async Task<string> FirstExpenseCategoryNameAsync()
    {
        using IServiceScope scope = CreateDbScope();

        return await scope.ServiceProvider.GetRequiredService<DeedDbContext>().Categories
            .Where(c => c.Type == CategoryType.Expenses)
            .OrderBy(c => c.Id)
            .Select(c => c.Name)
            .FirstAsync();
    }

    private async Task<int> SeedPendingRowAsync(
        string userId,
        BankTransactionType type = BankTransactionType.Payment)
    {
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        BankConnection connection = new()
        {
            Provider = BankProvider.Monobank,
            EncryptedToken = "not-a-real-token",
            AccountIban = $"UA{Guid.NewGuid():N}"[..29],
            ProviderAccountId = "account",
            Label = "Mono",
            Currency = "UAH",
            Status = BankConnectionStatus.Active,
            LastSyncAt = DateTimeOffset.UtcNow,
            CreatedBy = userId
        };
        db.BankConnections.Add(connection);
        await db.SaveChangesAsync();

        BankNotification notification = new()
        {
            Kind = BankNotificationKind.Transaction,
            Direction = BankTransactionDirection.Outgoing,
            Type = type,
            ExternalId = $"mono:{Guid.NewGuid():N}"[..20],
            Amount = 120m,
            Currency = "UAH",
            Counterparty = "Zxqv Holdings",
            OccurredAt = DateTimeOffset.UtcNow.AddMinutes(-30),
            BankConnectionId = connection.Id,
            ImportStatus = BankImportStatus.Pending,
            CreatedBy = userId
        };
        db.BankNotifications.Add(notification);
        await db.SaveChangesAsync();

        return notification.Id;
    }
}
