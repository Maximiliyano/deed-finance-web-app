using System.Data.Common;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Deed.DataMigrator;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Infrastructure.Persistence;
using Deed.Infrastructure.Persistence.Constants;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Deed.Tests.Integration.Endpoints.Persistence;

public sealed class DataMigratorEndToEndTests(DeedApiFactory factory)
    : IntegrationTest(factory, "api/capitals"), IAsyncLifetime
{
    private const string TargetDatabase = "DeedDB_MigratorTarget";

    private readonly DeedApiFactory _factory = factory;

    private static string TargetConnection()
    {
        DbConnectionStringBuilder builder = new()
        {
            ConnectionString = Environment.GetEnvironmentVariable(RequiresSqlServerSourceAndPostgresTargetFactAttribute.TargetVariable)!
        };
        builder.Remove("Initial Catalog");
        builder.Remove("DB");
        builder["Database"] = TargetDatabase;

        return builder.ConnectionString;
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

    private static async Task PostExpenseAsync(
        HttpClient client,
        int capitalId,
        int categoryId,
        string paymentDate,
        string tag)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/expenses", new
        {
            capitalId,
            categoryId,
            amount = 100m,
            paymentDate,
            purpose = "Groceries",
            tagNames = new[] { tag }
        });
        response.EnsureSuccessStatusCode();
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(RequiresSqlServerSourceAndPostgresTargetFactAttribute.TargetVariable)))
        {
            return;
        }

        await using DeedDbContext target = DeedDbContextFactory.Create(DatabaseProvider.PostgreSql, TargetConnection());
        await target.Database.EnsureDeletedAsync();
    }

    private static string Stamp(DateTimeOffset? value)
        => value?.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.ffffff'Z'", CultureInfo.InvariantCulture) ?? string.Empty;

    private static async Task<UserData> ReadUserDataAsync(
        DeedDbContext db,
        string userId)
    {
        List<Capital> capitals = await db.Capitals.IgnoreQueryFilters().Where(c => c.CreatedBy == userId).OrderBy(c => c.Id).ToListAsync();
        List<Expense> expenses = await db.Expenses.IgnoreQueryFilters().Where(e => e.CreatedBy == userId).OrderBy(e => e.Id).ToListAsync();
        List<Income> incomes = await db.Incomes.IgnoreQueryFilters().Where(i => i.CreatedBy == userId).OrderBy(i => i.Id).ToListAsync();
        List<Transfer> transfers = await db.Transfers.IgnoreQueryFilters().Where(t => t.CreatedBy == userId).OrderBy(t => t.Id).ToListAsync();
        List<string> tagLinks = await db.ExpenseTags.IgnoreQueryFilters()
            .Where(l => l.Expense.CreatedBy == userId)
            .OrderBy(l => l.Id)
            .Select(l => $"{l.Id}:{l.Tag.Name}")
            .ToListAsync();

        return new UserData(
            [.. capitals.Select(c => $"{c.Id}|{c.Name}|{c.Balance}|{c.Currency}|{c.IsDeleted}|{Stamp(c.DeletedAt)}|{c.CreatedBy}|{Stamp(c.CreatedAt)}|{c.UpdatedBy}")],
            [.. expenses.Select(e => $"{e.Id}|{e.CapitalId}|{e.CategoryId}|{e.Amount}|{Stamp(e.PaymentDate)}|{e.Purpose}|{Stamp(e.CreatedAt)}")],
            [.. incomes.Select(i => $"{i.Id}|{i.CapitalId}|{i.CategoryId}|{i.Amount}|{Stamp(i.PaymentDate)}")],
            [.. transfers.Select(t => $"{t.Id}|{t.Amount}|{t.DestinationAmount}|{Stamp(t.CreatedAt)}")],
            tagLinks,
            capitals.Count(c => c.RowVersion is { Length: > 0 }));
    }

    [RequiresSqlServerSourceAndPostgresTargetFact]
    public async Task Migrate_CopiesTheDataStepByStep_AndRefusesToOverwriteWithoutTruncate()
    {
        // Arrange
        string userId = NewUserId("migrate");
        string tag = $"Groceries{Guid.NewGuid().ToString("N")[..8]}";
        HttpClient client = ClientFor(userId);
        int main = await ApiHelpers.CreateCapitalAsync(client, "UAH", 1000m, "Main_Account");
        int usd = await ApiHelpers.CreateCapitalAsync(client, "USD", 200m, "Dollars");
        int removed = await ApiHelpers.CreateCapitalAsync(client, "EUR", 5m, "Removed");
        (await client.DeleteAsync($"/api/capitals/{removed}")).IsSuccessStatusCode.Should().BeTrue();
        int expenseCategory = await CreateCategoryAsync(client, 1);
        int incomeCategory = await CreateCategoryAsync(client, 2);
        await PostExpenseAsync(client, main, expenseCategory, "2026-07-01T12:30:00+03:00", tag);
        (await client.PostAsJsonAsync("/api/incomes", new
        {
            capitalId = main,
            categoryId = incomeCategory,
            amount = 500m,
            paymentDate = "2026-07-02T08:00:00+00:00",
            purpose = "Salary",
            tags = Array.Empty<string>()
        })).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.PostAsJsonAsync("/api/transfers", new
        {
            sourceCapitalId = main,
            destinationCapitalId = usd,
            amount = 400m,
            destinationAmount = 10m
        })).StatusCode.Should().Be(HttpStatusCode.OK);

        UserData sourceData;
        using (IServiceScope scope = CreateDbScope())
        {
            sourceData = await ReadUserDataAsync(scope.ServiceProvider.GetRequiredService<DeedDbContext>(), userId);
        }

        sourceData.Capitals.Should().HaveCount(3);
        sourceData.Capitals.Count(c => c.Contains("|True|", StringComparison.Ordinal)).Should().Be(1);

        MigratorOptions replace = new(_factory.ConnectionString, TargetConnection(), false, true, false, 50);

        // Act
        int firstRun = await MigrationRunner.RunAsync(replace, CancellationToken.None);

        // Assert
        firstRun.Should().Be(0);

        await using DeedDbContext target = DeedDbContextFactory.Create(DatabaseProvider.PostgreSql, TargetConnection());
        UserData copied = await ReadUserDataAsync(target, userId);

        copied.Capitals.Should().Equal(sourceData.Capitals);
        copied.Expenses.Should().Equal(sourceData.Expenses);
        copied.Incomes.Should().Equal(sourceData.Incomes);
        copied.Transfers.Should().Equal(sourceData.Transfers);
        copied.TagLinks.Should().Equal(sourceData.TagLinks).And.ContainSingle().Which.Should().EndWith($":{tag}");
        copied.CapitalsWithRowVersion.Should().Be(3);

        // Act
        MigratorOptions keep = replace with { TruncateTarget = false };
        int secondRun = await MigrationRunner.RunAsync(keep, CancellationToken.None);

        // Assert
        secondRun.Should().Be(2);
        (await ReadUserDataAsync(target, userId)).Should().BeEquivalentTo(copied);

        // Act
        int thirdRun = await MigrationRunner.RunAsync(replace, CancellationToken.None);

        // Assert
        thirdRun.Should().Be(0);
        (await ReadUserDataAsync(target, userId)).Should().BeEquivalentTo(copied);

        // Act
        int highestSourceId = sourceData.Capitals.Select(c => int.Parse(c.Split('|')[0], CultureInfo.InvariantCulture)).Max();
        Capital added = new() { Name = "After migration", Balance = 1m, Currency = CurrencyType.UAH };
        target.Capitals.Add(added);
        await target.SaveChangesAsync();

        // Assert
        added.Id.Should().BeGreaterThan(highestSourceId);
        added.RowVersion.Should().NotBeNullOrEmpty();
    }


    [RequiresSqlServerSourceAndPostgresTargetFact]
    public async Task Migrate_CopiesEveryOtherTable_AndTheVerificationPasses()
    {
        // Arrange
        string userId = NewUserId("migrateall");
        HttpClient client = ClientFor(userId);
        int capitalId = await ApiHelpers.CreateCapitalAsync(client, "UAH", 300m, "Everything");
        int categoryId = await CreateCategoryAsync(client, 1);
        string noteName = $"Counterparty {Guid.NewGuid():N}";

        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();

            db.BankNotifications.Add(new BankNotification
            {
                Kind = BankNotificationKind.Transaction,
                Direction = BankTransactionDirection.Outgoing,
                Type = BankTransactionType.Payment,
                ExternalId = $"migrate-{Guid.NewGuid():N}",
                Amount = 12.34m,
                BalanceAfter = 87.66m,
                Currency = "UAH",
                Counterparty = noteName,
                OccurredAt = new DateTimeOffset(2026, 3, 4, 22, 30, 0, TimeSpan.FromHours(2)),
                CreatedBy = userId
            });
            db.Debts.Add(new Debt
            {
                Item = "Loan",
                Amount = 150.5m,
                Currency = CurrencyType.UAH,
                Source = "Me",
                Recipient = "Friend",
                BorrowedAt = new DateTimeOffset(2026, 2, 1, 9, 0, 0, TimeSpan.Zero),
                CreatedBy = userId
            });
            db.Goals.Add(new Goal
            {
                Title = "Holiday",
                TargetAmount = 2000m,
                Currency = CurrencyType.UAH,
                CreatedBy = userId
            });
            db.UtilityBills.Add(new UtilityBill
            {
                Name = "Electricity",
                EstimatedAmount = 75.25m,
                Currency = CurrencyType.UAH,
                DueDayOfMonth = 15,
                CapitalId = capitalId,
                CategoryId = categoryId,
                CreatedBy = userId
            });
            db.BankContacts.Add(new BankContact
            {
                Name = "Olena Kovalenko",
                Kind = BankContactKind.Gift,
                CreatedBy = userId,
                Identifiers = [new BankContactIdentifier { Type = BankContactIdentifierType.Phone, Value = "501234567", CreatedBy = userId }]
            });
            db.BankRules.Add(new BankRule
            {
                Counterparty = noteName,
                Direction = BankTransactionDirection.Outgoing,
                Action = BankRuleAction.Category,
                CategoryId = categoryId,
                CreatedBy = userId
            });
            await db.SaveChangesAsync();
        }

        MigratorOptions replace = new(_factory.ConnectionString, TargetConnection(), false, true, false, 50);

        // Act
        int exitCode = await MigrationRunner.RunAsync(replace, CancellationToken.None);

        // Assert
        exitCode.Should().Be(0);

        await using DeedDbContext target = DeedDbContextFactory.Create(DatabaseProvider.PostgreSql, TargetConnection());

        BankNotification notification = await target.BankNotifications.SingleAsync(n => n.CreatedBy == userId);
        notification.Amount.Should().Be(12.34m);
        notification.BalanceAfter.Should().Be(87.66m);
        notification.Counterparty.Should().Be(noteName);
        notification.OccurredAt.UtcDateTime.Should().Be(new DateTime(2026, 3, 4, 20, 30, 0, DateTimeKind.Utc));

        (await target.Debts.SingleAsync(d => d.CreatedBy == userId)).Amount.Should().Be(150.5m);
        (await target.Goals.SingleAsync(g => g.CreatedBy == userId)).TargetAmount.Should().Be(2000m);
        (await target.UtilityBills.SingleAsync(b => b.CreatedBy == userId)).EstimatedAmount.Should().Be(75.25m);
        (await target.BankRules.SingleAsync(r => r.CreatedBy == userId)).CategoryId.Should().Be(categoryId);

        BankContact contact = await target.BankContacts.Include(c => c.Identifiers).SingleAsync(c => c.CreatedBy == userId);
        contact.Name.Should().Be("Olena Kovalenko");
        contact.Identifiers.Should().ContainSingle().Which.Value.Should().Be("501234567");
    }

    private sealed record UserData(
        List<string> Capitals,
        List<string> Expenses,
        List<string> Incomes,
        List<string> Transfers,
        List<string> TagLinks,
        int CapitalsWithRowVersion);
}
