using System.Net;
using System.Net.Http.Json;
using Deed.Application.Abstractions.Caching;
using Deed.Application.BankConnections.Responses;
using Deed.Application.Transfers.Responses;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Infrastructure.Persistence;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Deed.Tests.Integration.Endpoints.Bank;

public sealed class BankLinkingEndpointTests(DeedApiFactory factory)
    : IntegrationTest(factory, "api/bank-connections")
{
    [Fact]
    public async Task UnlinkAndReconnect_ReusesTheSameCapitalInsteadOfCreatingADuplicate()
    {
        // Arrange
        string userId = NewUserId("owner");
        string iban = $"UA{Guid.NewGuid():N}"[..29];
        HttpClient user = ClientFor(userId);
        int first = await SeedConnectionAsync(userId, iban);

        // Act
        HttpResponseMessage generate = await user.PostAsync($"/api/bank-connections/{first}/capital", null);

        // Assert
        generate.StatusCode.Should().Be(HttpStatusCode.OK);
        BankCapitalGenerationResponse? generated = await generate.Content.ReadFromJsonAsync<BankCapitalGenerationResponse>();
        int capitalId = generated!.CapitalId;
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).IsManaged.Should().BeTrue();
        (await ApiHelpers.ListCapitalsAsync(user)).Where(c => c.CreatedBy == userId).Should().ContainSingle();

        // Act
        HttpResponseMessage otherUnlinks = await ClientFor(NewUserId("other")).DeleteAsync($"/api/bank-connections/{first}");

        // Assert
        otherUnlinks.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).IsManaged.Should().BeTrue();

        // Act
        HttpResponseMessage unlink = await user.DeleteAsync($"/api/bank-connections/{first}");

        // Assert
        unlink.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).IsManaged.Should().BeFalse();
        (await user.GetFromJsonAsync<List<BankConnectionResponse>>("/api/bank-connections")).Should().BeEmpty();

        // Act
        HttpResponseMessage unlinkAgain = await user.DeleteAsync($"/api/bank-connections/{first}");

        // Assert
        unlinkAgain.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await unlinkAgain.Content.ReadAsStringAsync()).Should().Contain("Bank.NotConnected");

        // Act
        int second = await SeedConnectionAsync(userId, iban);
        HttpResponseMessage regenerate = await user.PostAsync($"/api/bank-connections/{second}/capital", null);

        // Assert
        regenerate.StatusCode.Should().Be(HttpStatusCode.OK);
        BankCapitalGenerationResponse? reused = await regenerate.Content.ReadFromJsonAsync<BankCapitalGenerationResponse>();
        reused!.CapitalId.Should().Be(capitalId);
        (await ApiHelpers.ListCapitalsAsync(user)).Where(c => c.CreatedBy == userId).Should().ContainSingle();
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).IsManaged.Should().BeTrue();
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        (await db.Capitals.SingleAsync(c => c.Id == capitalId)).BankConnectionId.Should().Be(second);
    }

    [Fact]
    public async Task Reconnect_AnotherAccount_StillCreatesItsOwnCapital()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int first = await SeedConnectionAsync(userId, $"UA{Guid.NewGuid():N}"[..29]);
        BankCapitalGenerationResponse firstCapital = (await (await user.PostAsync($"/api/bank-connections/{first}/capital", null)).Content.ReadFromJsonAsync<BankCapitalGenerationResponse>())!;
        await user.DeleteAsync($"/api/bank-connections/{first}");

        // Act
        int otherAccount = await SeedConnectionAsync(userId, $"UA{Guid.NewGuid():N}"[..29]);
        BankCapitalGenerationResponse secondCapital = (await (await user.PostAsync($"/api/bank-connections/{otherAccount}/capital", null)).Content.ReadFromJsonAsync<BankCapitalGenerationResponse>())!;

        // Assert
        secondCapital.CapitalId.Should().NotBe(firstCapital.CapitalId);
        (await ApiHelpers.ListCapitalsAsync(user)).Where(c => c.CreatedBy == userId).Should().HaveCount(2);
    }

    [Fact]
    public async Task Rematch_TurnsAnExpenseAndAnIncomeOnTwoCardsIntoOneTransfer()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int capitalA = await ApiHelpers.CreateCapitalAsync(user, "UAH", 500m, "Card A");
        int capitalB = await ApiHelpers.CreateCapitalAsync(user, "UAH", 700m, "Card B");
        DateTimeOffset moment = DateTimeOffset.UtcNow.AddHours(-3);
        decimal amount = UniqueAmount();
        string suffix = Guid.NewGuid().ToString("N")[..8];
        int connectionA = await SeedManagedConnectionAsync(userId, capitalA);
        int connectionB = await SeedManagedConnectionAsync(userId, capitalB);
        await SeedImportedAsync(userId, connectionA, capitalA, $"out-1-{suffix}", BankTransactionDirection.Outgoing, amount, moment);
        await SeedImportedAsync(userId, connectionB, capitalB, $"in-1-{suffix}", BankTransactionDirection.Incoming, amount, moment.AddMinutes(2));
        await SeedImportedAsync(userId, connectionA, capitalA, $"out-2-{suffix}", BankTransactionDirection.Outgoing, UniqueAmount(), moment.AddHours(1));

        // Act
        HttpResponseMessage rematch = await user.PostAsync("/api/bank-connections/transfers/rematch", null);

        // Assert
        rematch.StatusCode.Should().Be(HttpStatusCode.OK);
        (await rematch.Content.ReadFromJsonAsync<int>()).Should().Be(1);
        List<TransferResponse>? transfers = await user.GetFromJsonAsync<List<TransferResponse>>("/api/transfers");
        TransferResponse transfer = transfers.Should().ContainSingle().Subject;
        transfer.SourceCapitalId.Should().Be(capitalA);
        transfer.DestinationCapitalId.Should().Be(capitalB);
        transfer.Amount.Should().Be(amount);
        transfer.DestinationAmount.Should().Be(amount);
        (await ApiHelpers.GetCapitalAsync(user, capitalA)).Balance.Should().Be(500m);
        (await ApiHelpers.GetCapitalAsync(user, capitalB)).Balance.Should().Be(700m);
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            (await db.Expenses.IgnoreQueryFilters().SingleAsync(e => e.BankExternalId == $"out-1-{suffix}")).IsDeleted.Should().BeTrue();
            (await db.Incomes.IgnoreQueryFilters().SingleAsync(i => i.BankExternalId == $"in-1-{suffix}")).IsDeleted.Should().BeTrue();
            (await db.Expenses.IgnoreQueryFilters().SingleAsync(e => e.BankExternalId == $"out-2-{suffix}")).IsDeleted.Should().BeFalse();
        }

        // Act
        HttpResponseMessage again = await user.PostAsync("/api/bank-connections/transfers/rematch", null);

        // Assert
        (await again.Content.ReadFromJsonAsync<int>()).Should().Be(0);
        (await user.GetFromJsonAsync<List<TransferResponse>>("/api/transfers")).Should().ContainSingle();
    }

    [Fact]
    public async Task Rematch_DifferentAmountsOnOwnCards_NeverBecomeATransfer()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int capitalA = await ApiHelpers.CreateCapitalAsync(user, "UAH", 500m);
        int capitalB = await ApiHelpers.CreateCapitalAsync(user, "UAH", 700m);
        DateTimeOffset moment = DateTimeOffset.UtcNow.AddHours(-3);
        decimal amount = UniqueAmount();
        string suffix = Guid.NewGuid().ToString("N")[..8];
        int connectionA = await SeedManagedConnectionAsync(userId, capitalA);
        int connectionB = await SeedManagedConnectionAsync(userId, capitalB);
        await SeedImportedAsync(userId, connectionA, capitalA, $"own-out-{suffix}", BankTransactionDirection.Outgoing, amount, moment);
        await SeedImportedAsync(userId, connectionB, capitalB, $"own-in-{suffix}", BankTransactionDirection.Incoming, amount + 1m, moment.AddMinutes(1));

        // Act
        HttpResponseMessage rematch = await user.PostAsync("/api/bank-connections/transfers/rematch", null);

        // Assert
        (await rematch.Content.ReadFromJsonAsync<int>()).Should().Be(0);
        (await user.GetFromJsonAsync<List<TransferResponse>>("/api/transfers")).Should().BeEmpty();
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        (await db.Expenses.SingleAsync(e => e.BankExternalId == $"own-out-{suffix}")).IsDeleted.Should().BeFalse();
        (await db.Incomes.SingleAsync(i => i.BankExternalId == $"own-in-{suffix}")).IsDeleted.Should().BeFalse();
    }

    [Fact]
    public async Task Rematch_IdenticalTransactionOfAnotherUser_LabelsEachRecordWithTheOtherPersonAndNeverMergesThem()
    {
        // Arrange
        string token = Guid.NewGuid().ToString("N")[..8];
        string aliceId = NewUserId("alice");
        string bobId = NewUserId("bob");
        string carolId = NewUserId("carol");
        HttpClient alice = ClientFor(aliceId, $"alice.{token}@example.com");
        HttpClient bob = ClientFor(bobId, $"bob.{token}@example.com");
        HttpClient carol = ClientFor(carolId, $"carol.{token}@example.com");
        await ApiHelpers.SaveSettingsAsync(alice);
        await ApiHelpers.SaveSettingsAsync(bob);
        await ApiHelpers.SaveSettingsAsync(carol);
        int aliceCapital = await ApiHelpers.CreateCapitalAsync(alice, "UAH", 900m);
        int bobCapital = await ApiHelpers.CreateCapitalAsync(bob, "UAH", 100m);
        int carolCapital = await ApiHelpers.CreateCapitalAsync(carol, "UAH", 100m);
        DateTimeOffset moment = DateTimeOffset.UtcNow.AddHours(-5);
        decimal amount = UniqueAmount();
        string suffix = Guid.NewGuid().ToString("N")[..8];
        int aliceConnection = await SeedManagedConnectionAsync(aliceId, aliceCapital);
        int bobConnection = await SeedManagedConnectionAsync(bobId, bobCapital);
        int carolConnection = await SeedManagedConnectionAsync(carolId, carolCapital);
        await SeedImportedAsync(aliceId, aliceConnection, aliceCapital, $"alice-out-{suffix}", BankTransactionDirection.Outgoing, amount, moment);
        await SeedImportedAsync(bobId, bobConnection, bobCapital, $"bob-in-{suffix}", BankTransactionDirection.Incoming, amount, moment.AddMinutes(3));
        await SeedImportedAsync(carolId, carolConnection, carolCapital, $"carol-in-{suffix}", BankTransactionDirection.Incoming, amount + 1m, moment.AddMinutes(3));

        // Act
        HttpResponseMessage aliceRematch = await alice.PostAsync("/api/bank-connections/transfers/rematch", null);

        // Assert
        (await aliceRematch.Content.ReadFromJsonAsync<int>()).Should().Be(1);
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            Expense aliceExpense = await db.Expenses.SingleAsync(e => e.BankExternalId == $"alice-out-{suffix}");
            aliceExpense.IsDeleted.Should().BeFalse();
            aliceExpense.Purpose.Should().Be("Deed user bo***@example.com");
            (await db.Incomes.SingleAsync(i => i.BankExternalId == $"bob-in-{suffix}")).Purpose.Should().BeNull("Bob's record changes only when Bob's own match runs");
            (await db.Incomes.SingleAsync(i => i.BankExternalId == $"carol-in-{suffix}")).Purpose.Should().BeNull();
            (await db.Transfers.AnyAsync(t => t.CreatedBy == aliceId || t.CreatedBy == bobId)).Should().BeFalse();
        }

        // Act
        HttpResponseMessage aliceAgain = await alice.PostAsync("/api/bank-connections/transfers/rematch", null);
        HttpResponseMessage bobRematch = await bob.PostAsync("/api/bank-connections/transfers/rematch", null);

        // Assert
        (await aliceAgain.Content.ReadFromJsonAsync<int>()).Should().Be(0);
        (await bobRematch.Content.ReadFromJsonAsync<int>()).Should().Be(1);
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            (await db.Incomes.SingleAsync(i => i.BankExternalId == $"bob-in-{suffix}")).Purpose.Should().Be("Deed user al***@example.com");
            (await db.Expenses.SingleAsync(e => e.BankExternalId == $"alice-out-{suffix}")).Purpose.Should().Be("Deed user bo***@example.com");
        }

        // Act
        HttpResponseMessage carolRematch = await carol.PostAsync("/api/bank-connections/transfers/rematch", null);

        // Assert
        (await carolRematch.Content.ReadFromJsonAsync<int>()).Should().Be(0);
    }

    [Fact]
    public async Task Generate_TransactionsNoRuleRecognises_LandInTheOtherCategoriesInsteadOfStayingStaged()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int connectionId = await SeedConnectionAsync(userId, $"UA{Guid.NewGuid():N}"[..29]);
        string suffix = Guid.NewGuid().ToString("N")[..8];
        DateTimeOffset moment = DateTimeOffset.UtcNow.AddDays(-2);
        await SeedStagedAsync(userId, connectionId, $"top-up-{suffix}", BankTransactionDirection.Incoming, UniqueAmount(), moment, "Ivan P.", BankTransactionType.Transfer);
        await SeedStagedAsync(userId, connectionId, $"spend-{suffix}", BankTransactionDirection.Outgoing, UniqueAmount(), moment.AddMinutes(30), "Unknown merchant", BankTransactionType.Payment);

        // Act
        HttpResponseMessage generate = await user.PostAsync($"/api/bank-connections/{connectionId}/capital", null);

        // Assert
        generate.StatusCode.Should().Be(HttpStatusCode.OK);
        (await generate.Content.ReadFromJsonAsync<BankCapitalGenerationResponse>())!.Imported.Should().Be(2);
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        Income income = await db.Incomes.Include(i => i.Category).SingleAsync(i => i.BankExternalId == $"top-up-{suffix}");
        income.Category!.Name.Should().Be("Other income");
        Expense expense = await db.Expenses.Include(e => e.Category).SingleAsync(e => e.BankExternalId == $"spend-{suffix}");
        expense.Category.Name.Should().Be("Other");
        (await db.BankNotifications.Where(n => n.CreatedBy == userId).AllAsync(n => n.ImportStatus == BankImportStatus.Imported)).Should().BeTrue();
    }

    [Fact]
    public async Task Generate_OtherCategoriesMissing_AreCreatedOnceInsteadOfLeavingTheTransactionsStaged()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int connectionId = await SeedConnectionAsync(userId, $"UA{Guid.NewGuid():N}"[..29]);
        string suffix = Guid.NewGuid().ToString("N")[..8];
        DateTimeOffset moment = DateTimeOffset.UtcNow.AddDays(-2);
        await SeedStagedAsync(userId, connectionId, $"top-up-{suffix}", BankTransactionDirection.Incoming, UniqueAmount(), moment, "Ivan P.", BankTransactionType.Transfer);
        await SeedStagedAsync(userId, connectionId, $"spend-{suffix}", BankTransactionDirection.Outgoing, UniqueAmount(), moment.AddMinutes(30), "Переказ на карту", BankTransactionType.Transfer);
        List<int> originals = await SetOtherCategoriesDeletedAsync(deleted: true, []);

        try
        {
            // Act
            HttpResponseMessage generate = await user.PostAsync($"/api/bank-connections/{connectionId}/capital", null);

            // Assert
            generate.StatusCode.Should().Be(HttpStatusCode.OK);
            (await generate.Content.ReadFromJsonAsync<BankCapitalGenerationResponse>())!.Imported.Should().Be(2);
            using IServiceScope scope = CreateDbScope();
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            Income income = await db.Incomes.Include(i => i.Category).SingleAsync(i => i.BankExternalId == $"top-up-{suffix}");
            income.Category!.Name.Should().Be("Other income");
            originals.Should().NotContain(income.CategoryId);
            Expense expense = await db.Expenses.Include(e => e.Category).SingleAsync(e => e.BankExternalId == $"spend-{suffix}");
            expense.Category.Name.Should().Be("Other");
            originals.Should().NotContain(expense.CategoryId);
            (await db.BankNotifications.Where(n => n.CreatedBy == userId).AllAsync(n => n.ImportStatus == BankImportStatus.Imported)).Should().BeTrue();
            (await db.Categories.CountAsync(c => c.Name == "Other" && c.Type == CategoryType.Expenses)).Should().Be(1);
            (await db.Categories.CountAsync(c => c.Name == "Other income" && c.Type == CategoryType.Incomes)).Should().Be(1);
        }
        finally
        {
            await SetOtherCategoriesDeletedAsync(deleted: false, originals);
        }
    }

    [Fact]
    public async Task Generate_ConnectionDefaultCategory_WinsOverTheOtherFallback()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int connectionId = await SeedConnectionAsync(userId, $"UA{Guid.NewGuid():N}"[..29]);
        string suffix = Guid.NewGuid().ToString("N")[..8];
        int salaryId;
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            salaryId = await db.Categories.Where(c => c.Name == "Salary" && c.Type == CategoryType.Incomes).Select(c => c.Id).FirstAsync();
            BankConnection connection = await db.BankConnections.SingleAsync(c => c.Id == connectionId);
            connection.IncomeCategoryId = salaryId;
            await db.SaveChangesAsync();
        }

        await SeedStagedAsync(userId, connectionId, $"top-up-{suffix}", BankTransactionDirection.Incoming, UniqueAmount(), DateTimeOffset.UtcNow.AddDays(-1), "Ivan P.", BankTransactionType.Transfer);

        // Act
        HttpResponseMessage generate = await user.PostAsync($"/api/bank-connections/{connectionId}/capital", null);

        // Assert
        generate.StatusCode.Should().Be(HttpStatusCode.OK);
        using IServiceScope check = CreateDbScope();
        DeedDbContext verify = check.ServiceProvider.GetRequiredService<DeedDbContext>();
        (await verify.Incomes.SingleAsync(i => i.BankExternalId == $"top-up-{suffix}")).CategoryId.Should().Be(salaryId);
    }

    private static decimal UniqueAmount()
        => 1000m + Random.Shared.Next(1, 800_000) / 100m;

    private async Task<List<int>> SetOtherCategoriesDeletedAsync(bool deleted, List<int> originals)
    {
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();

        if (deleted)
        {
            List<Category> live = await db.Categories
                .Where(c => c.Name == "Other" && c.Type == CategoryType.Expenses || c.Name == "Other income" && c.Type == CategoryType.Incomes)
                .ToListAsync();

            live.ForEach(c => c.IsDeleted = true);
            originals = live.Select(c => c.Id).ToList();
        }
        else
        {
            List<Category> created = await db.Categories
                .Where(c => !originals.Contains(c.Id) && (c.Name == "Other" && c.Type == CategoryType.Expenses || c.Name == "Other income" && c.Type == CategoryType.Incomes))
                .ToListAsync();

            created.ForEach(c => c.IsDeleted = true);

            List<Category> restored = await db.Categories.IgnoreQueryFilters().Where(c => originals.Contains(c.Id)).ToListAsync();

            restored.ForEach(c => c.IsDeleted = false);
        }

        await db.SaveChangesAsync();
        await scope.ServiceProvider.GetRequiredService<ICacheService>().RemoveCategoriesAsync();

        return originals;
    }

    private async Task<int> SeedConnectionAsync(string userId, string iban)
    {
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        BankConnection connection = new()
        {
            Provider = BankProvider.Monobank,
            EncryptedToken = "not-a-real-token",
            AccountIban = iban,
            ProviderAccountId = "account",
            Label = "Mono",
            Currency = "UAH",
            Status = BankConnectionStatus.Active,
            LastSyncAt = DateTimeOffset.UtcNow,
            CreatedBy = userId
        };

        db.BankConnections.Add(connection);
        await db.SaveChangesAsync();

        return connection.Id;
    }

    private async Task<int> SeedManagedConnectionAsync(string userId, int capitalId)
    {
        int connectionId = await SeedConnectionAsync(userId, $"UA{Guid.NewGuid():N}"[..29]);

        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        BankConnection connection = await db.BankConnections.SingleAsync(c => c.Id == connectionId);
        Capital capital = await db.Capitals.SingleAsync(c => c.Id == capitalId);

        connection.CapitalId = capitalId;
        capital.IsManaged = true;
        capital.BankConnectionId = connectionId;
        await db.SaveChangesAsync();

        return connectionId;
    }

    private async Task SeedStagedAsync(string userId, int connectionId, string externalId, BankTransactionDirection direction, decimal amount, DateTimeOffset at, string counterparty, BankTransactionType type)
    {
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();

        db.BankNotifications.Add(new BankNotification
        {
            Kind = BankNotificationKind.Transaction,
            Direction = direction,
            Type = type,
            ExternalId = externalId,
            Amount = amount,
            Currency = "UAH",
            Counterparty = counterparty,
            OccurredAt = at,
            BankConnectionId = connectionId,
            ImportStatus = BankImportStatus.None,
            CreatedBy = userId
        });

        await db.SaveChangesAsync();
    }

    private async Task SeedImportedAsync(string userId, int connectionId, int capitalId, string externalId, BankTransactionDirection direction, decimal amount, DateTimeOffset at)
    {
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        bool outgoing = direction == BankTransactionDirection.Outgoing;
        int categoryId = await db.Categories
            .Where(c => c.Type == (outgoing ? CategoryType.Expenses : CategoryType.Incomes))
            .Select(c => c.Id)
            .FirstAsync();

        db.BankNotifications.Add(new BankNotification
        {
            Kind = BankNotificationKind.Transaction,
            Direction = direction,
            Type = BankTransactionType.Payment,
            ExternalId = externalId,
            Amount = amount,
            Currency = "UAH",
            OccurredAt = at,
            BankConnectionId = connectionId,
            ImportStatus = BankImportStatus.Imported,
            CreatedBy = userId
        });

        if (outgoing)
        {
            db.Expenses.Add(new Expense { Amount = amount, PaymentDate = at, CategoryId = categoryId, CapitalId = capitalId, BankExternalId = externalId, CreatedBy = userId });
        }
        else
        {
            db.Incomes.Add(new Income { Amount = amount, PaymentDate = at, CategoryId = categoryId, CapitalId = capitalId, BankExternalId = externalId, CreatedBy = userId });
        }

        await db.SaveChangesAsync();
    }
}
