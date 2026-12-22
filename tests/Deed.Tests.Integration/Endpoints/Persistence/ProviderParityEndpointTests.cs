using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Deed.Application.Capitals.Responses;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Infrastructure.Persistence;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Deed.Tests.Integration.Endpoints.Persistence;

public sealed class ProviderParityEndpointTests(DeedApiFactory factory)
    : IntegrationTest(factory, "api/capitals")
{
    private static async Task SaveTimeZoneAsync(
        HttpClient client,
        string timeZoneId)
    {
        HttpResponseMessage response = await client.PutAsJsonAsync("/api/user-settings", new
        {
            currency = "UAH",
            balanceReminderEnabled = false,
            balanceReminderCron = (string?)null,
            expenseReminderEnabled = false,
            expenseReminderCron = (string?)null,
            debtReminderEnabled = false,
            debtReminderCron = (string?)null,
            emailNotificationsEnabled = false,
            timeZoneId
        });

        response.EnsureSuccessStatusCode();
    }

    private static BankNotification Payment(
        string userId,
        DateTimeOffset occurredAt,
        decimal amount)
        => new()
        {
            Kind = BankNotificationKind.Transaction,
            Direction = BankTransactionDirection.Outgoing,
            Type = BankTransactionType.Payment,
            ExternalId = $"parity-{Guid.NewGuid():N}",
            Amount = amount,
            Currency = "UAH",
            OccurredAt = occurredAt,
            ImportStatus = BankImportStatus.None,
            CreatedBy = userId
        };

    private async Task<List<(DateOnly Start, decimal Expense)>> ReadPeriodsAsync(
        HttpClient client,
        string period)
    {
        HttpResponseMessage response = await client.GetAsync(
            $"/api/bank-transactions/summary?period={period}&from=2026-01-01T00:00:00Z&to=2027-01-01T00:00:00Z");

        response.EnsureSuccessStatusCode();

        JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();
        JsonElement currencies = body.GetProperty("currencies");

        if (currencies.GetArrayLength() == 0)
        {
            return [];
        }

        return [.. currencies[0].GetProperty("periods").EnumerateArray()
            .Select(p => (DateOnly.Parse(p.GetProperty("start").GetString()!, CultureInfo.InvariantCulture), p.GetProperty("expense").GetDecimal()))
            .OrderBy(p => p.Item1)];
    }

    [Fact]
    public async Task TagCreate_NameDifferingOnlyInCase_IsRejectedAndStoresNothing()
    {
        // Arrange
        string name = $"Fuel{Guid.NewGuid().ToString("N")[..10]}";
        HttpClient client = ClientFor(NewUserId("tagcreate"));

        using (IServiceScope seed = CreateDbScope())
        {
            DeedDbContext seedDb = seed.ServiceProvider.GetRequiredService<DeedDbContext>();
            seedDb.Tags.Add(new Tag { Name = name.ToLowerInvariant() });
            await seedDb.SaveChangesAsync();
        }

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/tags", new { expenseId = 1, name = name.ToUpperInvariant() });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();

        (await db.Tags.CountAsync(t => t.Name.ToUpper() == name.ToUpper())).Should().Be(1);
    }

    [Fact]
    public async Task CapitalList_KeepsItsOrderAfterBalancesChange()
    {
        // Arrange
        HttpClient client = ClientFor(NewUserId("order"));
        int first = await ApiHelpers.CreateCapitalAsync(client, "UAH", 10m, "Order A");
        int second = await ApiHelpers.CreateCapitalAsync(client, "UAH", 20m, "Order B");
        int third = await ApiHelpers.CreateCapitalAsync(client, "UAH", 30m, "Order C");

        List<int> before = [.. (await ApiHelpers.ListCapitalsAsync(client)).Select(c => c.Id)];

        // Act
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            Capital touched = await db.Capitals.SingleAsync(c => c.Id == first);
            touched.Balance += 5m;
            await db.SaveChangesAsync();
        }

        List<CapitalResponse> afterList = await ApiHelpers.ListCapitalsAsync(client);

        // Assert
        before.Should().BeEquivalentTo([first, second, third]);
        afterList.Select(c => c.Id).Should().Equal(before);
        afterList.Single(c => c.Id == first).Balance.Should().Be(15m);
    }

    [Fact]
    public async Task BankSummary_DayPeriod_BucketsByTheUsersTimeZone()
    {
        // Arrange
        string userId = NewUserId("summaryday");
        HttpClient client = ClientFor(userId);
        await SaveTimeZoneAsync(client, "Europe/Kyiv");

        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            db.BankNotifications.AddRange(
                Payment(userId, new DateTimeOffset(2026, 11, 19, 21, 30, 0, TimeSpan.Zero), 40m),
                Payment(userId, new DateTimeOffset(2026, 11, 19, 22, 30, 0, TimeSpan.Zero), 60m));
            await db.SaveChangesAsync();
        }

        // Act
        List<(DateOnly Start, decimal Expense)> periods = await ReadPeriodsAsync(client, "day");

        // Assert
        periods.Should().Equal(
            (new DateOnly(2026, 11, 19), 40m),
            (new DateOnly(2026, 11, 20), 60m));
    }

    [Fact]
    public async Task BankSummary_MonthPeriod_MovesLateEveningOfTheLastDayToTheNextLocalMonth()
    {
        // Arrange
        string userId = NewUserId("summarymonth");
        HttpClient client = ClientFor(userId);
        await SaveTimeZoneAsync(client, "Europe/Kyiv");

        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            db.BankNotifications.AddRange(
                Payment(userId, new DateTimeOffset(2026, 11, 30, 21, 30, 0, TimeSpan.Zero), 10m),
                Payment(userId, new DateTimeOffset(2026, 11, 30, 22, 30, 0, TimeSpan.Zero), 25m));
            await db.SaveChangesAsync();
        }

        // Act
        List<(DateOnly Start, decimal Expense)> periods = await ReadPeriodsAsync(client, "month");

        // Assert
        periods.Should().Equal(
            (new DateOnly(2026, 11, 1), 10m),
            (new DateOnly(2026, 12, 1), 25m));
    }

    [Fact]
    public async Task BankSummary_UserWithoutTimeZone_BucketsInUtc()
    {
        // Arrange
        string userId = NewUserId("summaryutc");
        HttpClient client = ClientFor(userId);

        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            db.BankNotifications.Add(Payment(userId, new DateTimeOffset(2026, 11, 19, 22, 30, 0, TimeSpan.Zero), 60m));
            await db.SaveChangesAsync();
        }

        // Act
        List<(DateOnly Start, decimal Expense)> periods = await ReadPeriodsAsync(client, "day");

        // Assert
        periods.Should().Equal((new DateOnly(2026, 11, 19), 60m));
    }

    [Fact]
    public async Task BankSummary_OtherUsersTransactions_AreNotCounted()
    {
        // Arrange
        string userId = NewUserId("summaryown");
        string otherUserId = NewUserId("summaryother");
        HttpClient client = ClientFor(userId);

        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            db.BankNotifications.AddRange(
                Payment(userId, new DateTimeOffset(2026, 11, 19, 10, 0, 0, TimeSpan.Zero), 5m),
                Payment(otherUserId, new DateTimeOffset(2026, 11, 19, 10, 0, 0, TimeSpan.Zero), 500m));
            await db.SaveChangesAsync();
        }

        // Act
        List<(DateOnly Start, decimal Expense)> periods = await ReadPeriodsAsync(client, "day");

        // Assert
        periods.Should().Equal((new DateOnly(2026, 11, 19), 5m));
    }
}
