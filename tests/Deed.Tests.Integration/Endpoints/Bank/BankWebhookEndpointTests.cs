using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Deed.Application.BankConnections.Responses;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Infrastructure.Persistence;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Deed.Tests.Integration.Endpoints.Bank;

public sealed class BankWebhookEndpointTests(DeedApiFactory factory)
    : IntegrationTest(factory, "api/bank-webhooks/monobank")
{
    private const string Route = "/api/bank-webhooks/monobank";

    [Fact]
    public async Task Ping_AnyKeyOrNone_AnswersOkSoTheBankCanVerifyTheAddress()
    {
        // Act
        HttpResponseMessage withKey = await Client.GetAsync($"{Route}?key={NewKey()}");
        HttpResponseMessage withoutKey = await Client.GetAsync(Route);

        // Assert
        withKey.StatusCode.Should().Be(HttpStatusCode.OK);
        withoutKey.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Post_UnknownOrMissingKey_IsNotFoundAndStoresNothing()
    {
        // Arrange
        string userId = NewUserId("owner");
        string account = NewAccount();
        await SeedConnectionAsync(userId, account, NewKey());
        string id = NewId();

        // Act
        HttpResponseMessage unknown = await PostAsync(NewKey(), Event(account, id, -15050));
        HttpResponseMessage missing = await PostAsync(null, Event(account, id, -15050));

        // Assert
        unknown.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await unknown.Content.ReadAsStringAsync()).Should().Contain("Bank.WebhookUnknown");
        missing.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await NotificationsAsync(userId)).Should().BeEmpty();
    }

    [Fact]
    public async Task Post_StatementItem_StoresTheTransactionForTheOwnerAndLeavesTheSyncTimeAlone()
    {
        // Arrange
        string userId = NewUserId("owner");
        string stranger = NewUserId("stranger");
        string account = NewAccount();
        string key = NewKey();
        DateTimeOffset lastSync = DateTimeOffset.UtcNow.AddHours(-3);
        int connectionId = await SeedConnectionAsync(userId, account, key, lastSyncAt: lastSync);
        string id = NewId();

        // Act
        HttpResponseMessage response = await PostAsync(key, Event(account, id, -15050, balance: 123456, mcc: 5411, description: "Silpo"));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        BankNotification stored = (await NotificationsAsync(userId)).Should().ContainSingle().Subject;
        stored.ExternalId.Should().Be($"mono:{id}");
        stored.Direction.Should().Be(BankTransactionDirection.Outgoing);
        stored.Amount.Should().Be(150.50m);
        stored.Currency.Should().Be("UAH");
        stored.Counterparty.Should().Be("Silpo");
        stored.Mcc.Should().Be(5411);
        stored.BalanceAfter.Should().Be(1234.56m);
        stored.BankConnectionId.Should().Be(connectionId);
        stored.ImportStatus.Should().Be(BankImportStatus.None);
        stored.CreatedBy.Should().Be(userId);
        (await NotificationsAsync(stranger)).Should().BeEmpty();
        (await LoadConnectionAsync(connectionId)).LastSyncAt.Should().BeCloseTo(lastSync, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task Post_SameEventTwice_IsStoredOnce()
    {
        // Arrange
        string userId = NewUserId("owner");
        string account = NewAccount();
        string key = NewKey();
        await SeedConnectionAsync(userId, account, key);
        string payload = Event(account, NewId(), -9900);

        // Act
        HttpResponseMessage first = await PostAsync(key, payload);
        HttpResponseMessage second = await PostAsync(key, payload);

        // Assert
        first.StatusCode.Should().Be(HttpStatusCode.OK);
        second.StatusCode.Should().Be(HttpStatusCode.OK);
        (await NotificationsAsync(userId)).Should().ContainSingle();
    }

    [Fact]
    public async Task Post_LinkedCapitalWithAutoImport_ChangesTheBalanceExactlyOncePerTransaction()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m);
        string account = NewAccount();
        string key = NewKey();
        await SeedConnectionAsync(userId, account, key, capitalId, autoImport: true);
        string spendId = NewId();
        string spend = Event(account, spendId, -15050);

        // Act
        HttpResponseMessage first = await PostAsync(key, spend);

        // Assert
        first.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).Balance.Should().Be(849.50m);
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            Expense expense = await db.Expenses.SingleAsync(e => e.CreatedBy == userId);
            expense.BankExternalId.Should().Be($"mono:{spendId}");
            expense.Amount.Should().Be(150.50m);
            expense.CapitalId.Should().Be(capitalId);
            (await db.Incomes.CountAsync(i => i.CreatedBy == userId)).Should().Be(0);
            (await db.BankNotifications.SingleAsync(n => n.CreatedBy == userId)).ImportStatus.Should().Be(BankImportStatus.Imported);
        }

        // Act
        HttpResponseMessage repeated = await PostAsync(key, spend);

        // Assert
        repeated.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).Balance.Should().Be(849.50m);

        // Act
        string topUpId = NewId();
        HttpResponseMessage income = await PostAsync(key, Event(account, topUpId, 20000, description: "John"));

        // Assert
        income.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).Balance.Should().Be(1049.50m);
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            (await db.Expenses.CountAsync(e => e.CreatedBy == userId)).Should().Be(1);
            Income stored = await db.Incomes.SingleAsync(i => i.CreatedBy == userId);
            stored.BankExternalId.Should().Be($"mono:{topUpId}");
            stored.Amount.Should().Be(200m);
            (await db.BankNotifications.CountAsync(n => n.CreatedBy == userId && n.ImportStatus == BankImportStatus.Imported)).Should().Be(2);
        }
    }

    [Fact]
    public async Task Post_LinkedCapitalWithoutAutoImport_WaitsForConfirmationAndKeepsTheBalance()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", 500m);
        string account = NewAccount();
        string key = NewKey();
        await SeedConnectionAsync(userId, account, key, capitalId, autoImport: false);

        // Act
        HttpResponseMessage response = await PostAsync(key, Event(account, NewId(), -10000));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await NotificationsAsync(userId)).Should().ContainSingle().Which.ImportStatus.Should().Be(BankImportStatus.Pending);
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).Balance.Should().Be(500m);
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        (await db.Expenses.CountAsync(e => e.CreatedBy == userId)).Should().Be(0);
    }

    [Fact]
    public async Task Post_EventForACardThatIsNotConnected_IsAcknowledgedAndIgnored()
    {
        // Arrange
        string userId = NewUserId("owner");
        string key = NewKey();
        await SeedConnectionAsync(userId, NewAccount(), key);

        // Act
        HttpResponseMessage response = await PostAsync(key, Event(NewAccount(), NewId(), -5000));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await NotificationsAsync(userId)).Should().BeEmpty();
    }

    [Fact]
    public async Task Post_ExcludedOrInvalidTokenConnection_IsAcknowledgedAndIgnored()
    {
        // Arrange
        string userId = NewUserId("owner");
        string excludedAccount = NewAccount();
        string invalidAccount = NewAccount();
        string key = NewKey();
        await SeedConnectionAsync(userId, excludedAccount, key, excluded: true);
        await SeedConnectionAsync(userId, invalidAccount, key, status: BankConnectionStatus.TokenInvalid);

        // Act
        HttpResponseMessage excluded = await PostAsync(key, Event(excludedAccount, NewId(), -5000));
        HttpResponseMessage invalid = await PostAsync(key, Event(invalidAccount, NewId(), -5000));

        // Assert
        excluded.StatusCode.Should().Be(HttpStatusCode.OK);
        invalid.StatusCode.Should().Be(HttpStatusCode.OK);
        (await NotificationsAsync(userId)).Should().BeEmpty();
    }

    [Fact]
    public async Task Post_SeveralCardsShareOneKey_EachEventLandsOnItsOwnConnection()
    {
        // Arrange
        string userId = NewUserId("owner");
        string key = NewKey();
        string accountA = NewAccount();
        string accountB = NewAccount();
        int connectionA = await SeedConnectionAsync(userId, accountA, key);
        int connectionB = await SeedConnectionAsync(userId, accountB, key);

        // Act
        await PostAsync(key, Event(accountB, NewId(), -1000));
        await PostAsync(key, Event(accountA, NewId(), -2000));
        await PostAsync(key, Event(accountA, NewId(), -3000));

        // Assert
        List<BankNotification> stored = await NotificationsAsync(userId);
        stored.Count(n => n.BankConnectionId == connectionA).Should().Be(2);
        stored.Count(n => n.BankConnectionId == connectionB).Should().Be(1);
    }

    [Fact]
    public async Task Post_AnotherUsersKey_CannotWriteIntoSomeoneElsesAccount()
    {
        // Arrange
        string aliceId = NewUserId("alice");
        string bobId = NewUserId("bob");
        string aliceAccount = NewAccount();
        string aliceKey = NewKey();
        string bobKey = NewKey();
        await SeedConnectionAsync(aliceId, aliceAccount, aliceKey);
        await SeedConnectionAsync(bobId, NewAccount(), bobKey);
        string payload = Event(aliceAccount, NewId(), -7700);

        // Act
        HttpResponseMessage withBobsKey = await PostAsync(bobKey, payload);

        // Assert
        withBobsKey.StatusCode.Should().Be(HttpStatusCode.OK);
        (await NotificationsAsync(aliceId)).Should().BeEmpty();
        (await NotificationsAsync(bobId)).Should().BeEmpty();

        // Act
        HttpResponseMessage withAlicesKey = await PostAsync(aliceKey, payload);

        // Assert
        withAlicesKey.StatusCode.Should().Be(HttpStatusCode.OK);
        (await NotificationsAsync(aliceId)).Should().ContainSingle();
        (await NotificationsAsync(bobId)).Should().BeEmpty();
    }

    [Fact]
    public async Task Post_KeyWrittenInADifferentCase_IsNotAccepted()
    {
        // Arrange
        string userId = NewUserId("owner");
        string account = NewAccount();
        string key = NewKey();
        await SeedConnectionAsync(userId, account, key);

        // Act
        HttpResponseMessage response = await PostAsync(key.ToUpperInvariant(), Event(account, NewId(), -5000));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await NotificationsAsync(userId)).Should().BeEmpty();
    }

    [Theory]
    [InlineData("""{ "type": "Ping" }""")]
    [InlineData("""{ "type": "StatementItem", "data": { "account": "x" } }""")]
    [InlineData("""[]""")]
    public async Task Post_PayloadThatIsNotAUsableStatementItem_IsAcknowledgedAndIgnored(string payload)
    {
        // Arrange
        string userId = NewUserId("owner");
        string key = NewKey();
        await SeedConnectionAsync(userId, NewAccount(), key);

        // Act
        HttpResponseMessage response = await PostAsync(key, payload);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await NotificationsAsync(userId)).Should().BeEmpty();
    }

    [Fact]
    public async Task Post_ZeroAmountItem_IsAcknowledgedAndIgnored()
    {
        // Arrange
        string userId = NewUserId("owner");
        string account = NewAccount();
        string key = NewKey();
        await SeedConnectionAsync(userId, account, key);

        // Act
        HttpResponseMessage response = await PostAsync(key, Event(account, NewId(), 0));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await NotificationsAsync(userId)).Should().BeEmpty();
    }

    [Fact]
    public async Task Post_MalformedJson_IsBadRequestAndStoresNothing()
    {
        // Arrange
        string userId = NewUserId("owner");
        string key = NewKey();
        await SeedConnectionAsync(userId, NewAccount(), key);

        // Act
        HttpResponseMessage response = await PostAsync(key, "this is not json");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await NotificationsAsync(userId)).Should().BeEmpty();
    }

    [Fact]
    public async Task ConnectionList_ShowsWhichConnectionsAreLive()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int live = await SeedConnectionAsync(userId, NewAccount(), NewKey());
        int polling = await SeedConnectionAsync(userId, NewAccount(), key: null);

        // Act
        List<BankConnectionResponse>? connections = await user.GetFromJsonAsync<List<BankConnectionResponse>>("/api/bank-connections");

        // Assert
        connections.Should().NotBeNull();
        connections!.Single(c => c.Id == live).WebhookActive.Should().BeTrue();
        connections.Single(c => c.Id == polling).WebhookActive.Should().BeFalse();
    }

    private static string NewKey() => $"{Guid.NewGuid():N}{Guid.NewGuid():N}";

    private static string NewId() => Guid.NewGuid().ToString("N")[..12];

    private static string NewAccount() => $"acc{Guid.NewGuid():N}"[..20];

    private static string Event(
        string account,
        string id,
        long amount,
        long? balance = null,
        int mcc = 5411,
        string description = "Silpo")
        => JsonSerializer.Serialize(new
        {
            type = "StatementItem",
            data = new
            {
                account,
                statementItem = new
                {
                    id,
                    time = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                    description,
                    mcc,
                    amount,
                    balance,
                    currencyCode = 980
                }
            }
        });

    private Task<HttpResponseMessage> PostAsync(
        string? key,
        string json)
        => Client.PostAsync(
            key is null ? Route : $"{Route}?key={key}",
            new StringContent(json, Encoding.UTF8, "application/json"));

    private async Task<List<BankNotification>> NotificationsAsync(string userId)
    {
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();

        return await db.BankNotifications.AsNoTracking().Where(n => n.CreatedBy == userId).ToListAsync();
    }

    private async Task<BankConnection> LoadConnectionAsync(int id)
    {
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();

        return await db.BankConnections.AsNoTracking().SingleAsync(c => c.Id == id);
    }

    private async Task<int> SeedConnectionAsync(
        string userId,
        string account,
        string? key,
        int? capitalId = null,
        bool autoImport = false,
        bool excluded = false,
        BankConnectionStatus status = BankConnectionStatus.Active,
        DateTimeOffset? lastSyncAt = null)
    {
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        BankConnection connection = new()
        {
            Provider = BankProvider.Monobank,
            EncryptedToken = "not-a-real-token",
            AccountIban = $"UA{Guid.NewGuid():N}"[..29],
            ProviderAccountId = account,
            WebhookKey = key,
            Label = "Mono",
            Currency = "UAH",
            CapitalId = capitalId,
            AutoImport = autoImport,
            IsExcluded = excluded,
            Status = status,
            LastSyncAt = lastSyncAt ?? DateTimeOffset.UtcNow,
            CreatedBy = userId
        };

        db.BankConnections.Add(connection);
        await db.SaveChangesAsync();

        return connection.Id;
    }
}
