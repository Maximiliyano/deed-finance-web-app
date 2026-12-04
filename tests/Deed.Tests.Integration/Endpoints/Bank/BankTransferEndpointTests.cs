using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Deed.Application.BankRules.Responses;
using Deed.Application.Debts.Responses;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Infrastructure.Persistence;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Deed.Tests.Integration.Endpoints.Bank;

public sealed class BankTransferEndpointTests(DeedApiFactory factory)
    : IntegrationTest(factory, "api/bank-notifications")
{
    private const string Counterparty = "Vasylyshyn Maksym";

    [Fact]
    public async Task AsTransfer_PendingIncoming_MovesMoneyFromTheManualCapitalAndCannotBeRepeated()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int salary = await ApiHelpers.CreateCapitalAsync(user, "UAH", 30000m, "Privat24 salary");
        (int connectionId, int bankCapital) = await SeedManagedConnectionAsync(userId, 1000m);
        string externalId = NewExternalId();
        int notificationId = await SeedNotificationAsync(userId, connectionId, externalId, BankTransactionDirection.Incoming, 30000m, BankImportStatus.Pending);

        // Act
        HttpResponseMessage first = await user.PostAsJsonAsync($"/api/bank-notifications/{notificationId}/as-transfer", new { capitalId = salary });

        // Assert
        first.StatusCode.Should().Be(HttpStatusCode.OK);
        (await first.Content.ReadFromJsonAsync<int>()).Should().Be(1);
        (await ApiHelpers.GetCapitalAsync(user, salary)).Balance.Should().Be(0m);
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(31000m);
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            Transfer transfer = await db.Transfers.SingleAsync(t => t.CreatedBy == userId);
            transfer.BankExternalId.Should().Be(externalId);
            transfer.SourceCapitalId.Should().Be(salary);
            transfer.DestinationCapitalId.Should().Be(bankCapital);
            transfer.Amount.Should().Be(30000m);
            transfer.DestinationAmount.Should().Be(30000m);
            (await db.BankNotifications.SingleAsync(n => n.Id == notificationId)).ImportStatus.Should().Be(BankImportStatus.Imported);
            (await db.Incomes.CountAsync(i => i.CreatedBy == userId)).Should().Be(0);
        }

        // Act
        HttpResponseMessage again = await user.PostAsJsonAsync($"/api/bank-notifications/{notificationId}/as-transfer", new { capitalId = salary });

        // Assert
        again.IsSuccessStatusCode.Should().BeFalse();
        (await ApiHelpers.GetCapitalAsync(user, salary)).Balance.Should().Be(0m);
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(31000m);
        using IServiceScope check = CreateDbScope();
        (await check.ServiceProvider.GetRequiredService<DeedDbContext>().Transfers.CountAsync(t => t.CreatedBy == userId)).Should().Be(1);
    }

    [Fact]
    public async Task AsTransfer_AlreadyImportedIncome_IsReplacedByTheTransferWithoutChangingTheBankBalance()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int salary = await ApiHelpers.CreateCapitalAsync(user, "UAH", 30000m);
        (int connectionId, int bankCapital) = await SeedManagedConnectionAsync(userId, 31000m);
        string externalId = NewExternalId();
        int notificationId = await SeedNotificationAsync(userId, connectionId, externalId, BankTransactionDirection.Incoming, 30000m, BankImportStatus.Imported);
        await SeedIncomeAsync(userId, bankCapital, externalId, 30000m);

        // Act
        HttpResponseMessage response = await user.PostAsJsonAsync($"/api/bank-notifications/{notificationId}/as-transfer", new { capitalId = salary });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(31000m);
        (await ApiHelpers.GetCapitalAsync(user, salary)).Balance.Should().Be(0m);
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        (await db.Incomes.IgnoreQueryFilters().SingleAsync(i => i.BankExternalId == externalId)).IsDeleted.Should().BeTrue();
        (await db.Transfers.SingleAsync(t => t.BankExternalId == externalId)).DestinationCapitalId.Should().Be(bankCapital);
    }

    [Fact]
    public async Task AsTransfer_CapitalOfAnotherUser_IsRejectedAndNothingChanges()
    {
        // Arrange
        string aliceId = NewUserId("alice");
        string bobId = NewUserId("bob");
        HttpClient alice = ClientFor(aliceId);
        HttpClient bob = ClientFor(bobId);
        int bobsCapital = await ApiHelpers.CreateCapitalAsync(bob, "UAH", 500m);
        (int connectionId, int aliceBank) = await SeedManagedConnectionAsync(aliceId, 1000m);
        int notificationId = await SeedNotificationAsync(aliceId, connectionId, NewExternalId(), BankTransactionDirection.Incoming, 100m, BankImportStatus.Pending);

        // Act
        HttpResponseMessage response = await alice.PostAsJsonAsync($"/api/bank-notifications/{notificationId}/as-transfer", new { capitalId = bobsCapital });

        // Assert
        response.IsSuccessStatusCode.Should().BeFalse();
        (await ApiHelpers.GetCapitalAsync(bob, bobsCapital)).Balance.Should().Be(500m);
        (await ApiHelpers.GetCapitalAsync(alice, aliceBank)).Balance.Should().Be(1000m);
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        (await db.Transfers.CountAsync(t => t.CreatedBy == aliceId || t.CreatedBy == bobId)).Should().Be(0);
        (await db.BankNotifications.SingleAsync(n => n.Id == notificationId)).ImportStatus.Should().Be(BankImportStatus.Pending);
    }

    [Fact]
    public async Task AsTransfer_OtherCurrency_NeedsTheAmountYouTypeAndUsesIt()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int dollars = await ApiHelpers.CreateCapitalAsync(user, "USD", 1000m);
        (int connectionId, int bankCapital) = await SeedManagedConnectionAsync(userId, 0m);
        int notificationId = await SeedNotificationAsync(userId, connectionId, NewExternalId(), BankTransactionDirection.Incoming, 4100m, BankImportStatus.Pending);

        // Act
        HttpResponseMessage missing = await user.PostAsJsonAsync($"/api/bank-notifications/{notificationId}/as-transfer", new { capitalId = dollars });

        // Assert
        missing.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await missing.Content.ReadAsStringAsync()).Should().Contain("Bank.OtherAmountRequired");
        (await ApiHelpers.GetCapitalAsync(user, dollars)).Balance.Should().Be(1000m);

        // Act
        HttpResponseMessage typed = await user.PostAsJsonAsync($"/api/bank-notifications/{notificationId}/as-transfer", new { capitalId = dollars, amount = 100m });

        // Assert
        typed.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.GetCapitalAsync(user, dollars)).Balance.Should().Be(900m);
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(4100m);
        using IServiceScope scope = CreateDbScope();
        Transfer transfer = await scope.ServiceProvider.GetRequiredService<DeedDbContext>().Transfers.SingleAsync(t => t.CreatedBy == userId);
        transfer.Amount.Should().Be(100m);
        transfer.DestinationAmount.Should().Be(4100m);
    }

    [Fact]
    public async Task RememberedRule_TurnsTheNextIncomingItemIntoATransferUntilTheRuleIsDeleted()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int salary = await ApiHelpers.CreateCapitalAsync(user, "UAH", 60000m);
        string key = $"{Guid.NewGuid():N}{Guid.NewGuid():N}";
        (int connectionId, int bankCapital) = await SeedManagedConnectionAsync(userId, 0m, webhookKey: key, account: $"acc{Guid.NewGuid():N}"[..20]);
        string account = await AccountOfAsync(connectionId);
        int firstId = await SeedNotificationAsync(userId, connectionId, NewExternalId(), BankTransactionDirection.Incoming, 30000m, BankImportStatus.Pending);

        // Act
        HttpResponseMessage first = await user.PostAsJsonAsync($"/api/bank-notifications/{firstId}/as-transfer", new { capitalId = salary, rememberRule = true });

        // Assert
        first.StatusCode.Should().Be(HttpStatusCode.OK);
        List<BankRuleResponse>? rules = await user.GetFromJsonAsync<List<BankRuleResponse>>("/api/bank-rules");
        BankRuleResponse rule = rules.Should().ContainSingle().Subject;
        rule.Counterparty.Should().Be(Counterparty);
        rule.Direction.Should().Be("Incoming");
        rule.CapitalId.Should().Be(salary);

        // Act
        HttpResponseMessage webhook = await PostWebhookAsync(key, account, Guid.NewGuid().ToString("N")[..12], 3000000);

        // Assert
        webhook.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.GetCapitalAsync(user, salary)).Balance.Should().Be(0m);
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            (await db.Transfers.CountAsync(t => t.CreatedBy == userId)).Should().Be(2);
            (await db.Incomes.CountAsync(i => i.CreatedBy == userId)).Should().Be(0);
        }

        // Act
        HttpResponseMessage delete = await user.DeleteAsync($"/api/bank-rules/{rule.Id}");
        HttpResponseMessage afterDelete = await PostWebhookAsync(key, account, Guid.NewGuid().ToString("N")[..12], 1000000);

        // Assert
        delete.StatusCode.Should().Be(HttpStatusCode.NoContent);
        afterDelete.StatusCode.Should().Be(HttpStatusCode.OK);
        (await user.GetFromJsonAsync<List<BankRuleResponse>>("/api/bank-rules")).Should().BeEmpty();
        (await ApiHelpers.GetCapitalAsync(user, salary)).Balance.Should().Be(0m);
        using IServiceScope after = CreateDbScope();
        DeedDbContext verify = after.ServiceProvider.GetRequiredService<DeedDbContext>();
        (await verify.Transfers.CountAsync(t => t.CreatedBy == userId)).Should().Be(2);
        (await verify.Incomes.CountAsync(i => i.CreatedBy == userId && i.Amount == 10000m)).Should().Be(1);
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().BeGreaterThan(0m);
    }

    [Fact]
    public async Task Rules_OfAnotherUser_CannotBeSeenOrDeleted()
    {
        // Arrange
        string aliceId = NewUserId("alice");
        HttpClient alice = ClientFor(aliceId);
        HttpClient bob = ClientFor(NewUserId("bob"));
        int salary = await ApiHelpers.CreateCapitalAsync(alice, "UAH", 100m);
        (int connectionId, _) = await SeedManagedConnectionAsync(aliceId, 0m);
        int notificationId = await SeedNotificationAsync(aliceId, connectionId, NewExternalId(), BankTransactionDirection.Incoming, 10m, BankImportStatus.Pending);
        await alice.PostAsJsonAsync($"/api/bank-notifications/{notificationId}/as-transfer", new { capitalId = salary, rememberRule = true });
        int ruleId = (await alice.GetFromJsonAsync<List<BankRuleResponse>>("/api/bank-rules"))!.Single().Id;

        // Act
        List<BankRuleResponse>? seenByBob = await bob.GetFromJsonAsync<List<BankRuleResponse>>("/api/bank-rules");
        HttpResponseMessage bobDeletes = await bob.DeleteAsync($"/api/bank-rules/{ruleId}");

        // Assert
        seenByBob.Should().BeEmpty();
        bobDeletes.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await alice.GetFromJsonAsync<List<BankRuleResponse>>("/api/bank-rules")).Should().ContainSingle();
    }

    [Fact]
    public async Task ConvertPast_ConvertsEveryMatchingImportedIncomeAndLeavesOtherPeopleAlone()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int salary = await ApiHelpers.CreateCapitalAsync(user, "UAH", 90000m);
        (int connectionId, int bankCapital) = await SeedManagedConnectionAsync(userId, 62000m);
        string older = NewExternalId();
        string old = NewExternalId();
        string current = NewExternalId();
        string john = NewExternalId();
        await SeedIncomeAsync(userId, bankCapital, older, 30000m);
        await SeedIncomeAsync(userId, bankCapital, old, 30000m);
        await SeedIncomeAsync(userId, bankCapital, john, 2000m);
        await SeedNotificationAsync(userId, connectionId, older, BankTransactionDirection.Incoming, 30000m, BankImportStatus.Imported);
        await SeedNotificationAsync(userId, connectionId, old, BankTransactionDirection.Incoming, 30000m, BankImportStatus.Imported);
        await SeedNotificationAsync(userId, connectionId, john, BankTransactionDirection.Incoming, 2000m, BankImportStatus.Imported, "John");
        int currentId = await SeedNotificationAsync(userId, connectionId, current, BankTransactionDirection.Incoming, 30000m, BankImportStatus.Pending);

        // Act
        HttpResponseMessage response = await user.PostAsJsonAsync($"/api/bank-notifications/{currentId}/as-transfer", new { capitalId = salary, rememberRule = true, convertPast = true });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<int>()).Should().Be(3);
        (await ApiHelpers.GetCapitalAsync(user, salary)).Balance.Should().Be(0m);
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        (await db.Transfers.CountAsync(t => t.CreatedBy == userId)).Should().Be(3);
        (await db.Incomes.IgnoreQueryFilters().Where(i => i.BankExternalId == older || i.BankExternalId == old).AllAsync(i => i.IsDeleted)).Should().BeTrue();
        (await db.Incomes.SingleAsync(i => i.BankExternalId == john)).IsDeleted.Should().BeFalse();
    }

    [Fact]
    public async Task DeletingABankTransfer_RestoresOnlyTheManualCapitalAndReopensTheBankRow()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int salary = await ApiHelpers.CreateCapitalAsync(user, "UAH", 30000m);
        (int connectionId, int bankCapital) = await SeedManagedConnectionAsync(userId, 1000m);
        int notificationId = await SeedNotificationAsync(userId, connectionId, NewExternalId(), BankTransactionDirection.Incoming, 30000m, BankImportStatus.Pending);
        await user.PostAsJsonAsync($"/api/bank-notifications/{notificationId}/as-transfer", new { capitalId = salary });
        int transferId;
        using (IServiceScope scope = CreateDbScope())
        {
            transferId = await scope.ServiceProvider.GetRequiredService<DeedDbContext>().Transfers.Where(t => t.CreatedBy == userId).Select(t => t.Id).SingleAsync();
        }

        // Act
        HttpResponseMessage delete = await user.DeleteAsync($"/api/transfers/{transferId}");

        // Assert
        delete.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ApiHelpers.GetCapitalAsync(user, salary)).Balance.Should().Be(30000m);
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(31000m);
        using IServiceScope check = CreateDbScope();
        DeedDbContext db = check.ServiceProvider.GetRequiredService<DeedDbContext>();
        (await db.Transfers.IgnoreQueryFilters().SingleAsync(t => t.Id == transferId)).IsDeleted.Should().BeTrue();
        (await db.BankNotifications.SingleAsync(n => n.Id == notificationId)).ImportStatus.Should().Be(BankImportStatus.Pending);
    }

    [Fact]
    public async Task ManagedExpense_NoteCategoryAndTagsCanBeEditedButNotTheAmount()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        (_, int bankCapital) = await SeedManagedConnectionAsync(userId, 850m);
        string externalId = NewExternalId();
        int expenseId;
        int otherCategory;
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            List<int> categories = await db.Categories.Where(c => c.Type == CategoryType.Expenses).Select(c => c.Id).Take(2).ToListAsync();
            otherCategory = categories[1];
            Expense expense = new() { Amount = 150m, PaymentDate = DateTimeOffset.UtcNow.AddHours(-2), CategoryId = categories[0], CapitalId = bankCapital, Purpose = "Silpo", BankExternalId = externalId, CreatedBy = userId };
            db.Expenses.Add(expense);
            await db.SaveChangesAsync();
            expenseId = expense.Id;
        }

        // Act
        HttpResponseMessage edit = await user.PutAsJsonAsync("/api/expenses", new { id = expenseId, categoryId = otherCategory, amount = 150m, purpose = "Weekly shopping", tagNames = new[] { "home" } });
        HttpResponseMessage amountChange = await user.PutAsJsonAsync("/api/expenses", new { id = expenseId, amount = 99m, purpose = "Hacked" });

        // Assert
        edit.IsSuccessStatusCode.Should().BeTrue();
        amountChange.IsSuccessStatusCode.Should().BeFalse();
        using IServiceScope check = CreateDbScope();
        Expense stored = await check.ServiceProvider.GetRequiredService<DeedDbContext>().Expenses
            .Include(e => e.Tags).ThenInclude(t => t.Tag)
            .SingleAsync(e => e.Id == expenseId);
        stored.Purpose.Should().Be("Weekly shopping");
        stored.CategoryId.Should().Be(otherCategory);
        stored.Amount.Should().Be(150m);
        stored.Tags.Select(t => t.Tag!.Name).Should().ContainSingle().Which.Should().Be("home");
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(850m);
    }

    [Fact]
    public async Task AsCategory_PendingRow_IsImportedWithTheCategoryAndTheRuleIsRememberedOnce()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        (int connectionId, int bankCapital) = await SeedManagedConnectionAsync(userId, 1000m);
        (int first, int second) = await GetCategoryIdsAsync(CategoryType.Expenses);
        int notificationId = await SeedNotificationAsync(userId, connectionId, NewExternalId(), BankTransactionDirection.Outgoing, 150m, BankImportStatus.Pending, "Silpo");

        // Act
        HttpResponseMessage response = await user.PostAsJsonAsync($"/api/bank-notifications/{notificationId}/as-category", new { categoryId = first, rememberRule = true });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<int>()).Should().Be(1);
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(850m);
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            (await db.Expenses.SingleAsync(e => e.CreatedBy == userId)).CategoryId.Should().Be(first);
            (await db.BankNotifications.SingleAsync(n => n.Id == notificationId)).ImportStatus.Should().Be(BankImportStatus.Imported);
        }

        BankRuleResponse rule = (await user.GetFromJsonAsync<List<BankRuleResponse>>("/api/bank-rules"))!.Should().ContainSingle().Subject;
        rule.Action.Should().Be("Category");
        rule.CategoryId.Should().Be(first);
        rule.CapitalId.Should().BeNull();

        // Act
        int again = await SeedNotificationAsync(userId, connectionId, NewExternalId(), BankTransactionDirection.Outgoing, 40m, BankImportStatus.Imported, "Silpo");
        await SeedExpenseAsync(userId, bankCapital, await GetExternalIdAsync(again), 40m, first);
        HttpResponseMessage recategorise = await user.PostAsJsonAsync($"/api/bank-notifications/{again}/as-category", new { categoryId = second, rememberRule = true });

        // Assert
        recategorise.StatusCode.Should().Be(HttpStatusCode.OK);
        List<BankRuleResponse>? rules = await user.GetFromJsonAsync<List<BankRuleResponse>>("/api/bank-rules");
        rules.Should().ContainSingle().Which.CategoryId.Should().Be(second);
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(850m);
    }

    [Fact]
    public async Task CategoryRule_NextWebhookItemFromTheSamePlaceLandsInThatCategory()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        string key = $"{Guid.NewGuid():N}{Guid.NewGuid():N}";
        string account = $"acc{Guid.NewGuid():N}"[..20];
        (int connectionId, int bankCapital) = await SeedManagedConnectionAsync(userId, 1000m, webhookKey: key, account: account);
        (int category, _) = await GetCategoryIdsAsync(CategoryType.Expenses);
        int notificationId = await SeedNotificationAsync(userId, connectionId, NewExternalId(), BankTransactionDirection.Outgoing, 150m, BankImportStatus.Pending, "Silpo");
        await user.PostAsJsonAsync($"/api/bank-notifications/{notificationId}/as-category", new { categoryId = category, rememberRule = true });

        // Act
        HttpResponseMessage webhook = await PostWebhookAsync(key, account, Guid.NewGuid().ToString("N")[..12], -4500, "Silpo");

        // Assert
        webhook.StatusCode.Should().Be(HttpStatusCode.OK);
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        List<Expense> expenses = await db.Expenses.Where(e => e.CreatedBy == userId).OrderBy(e => e.Id).ToListAsync();
        expenses.Should().HaveCount(2);
        expenses[1].Amount.Should().Be(45m);
        expenses[1].CategoryId.Should().Be(category);
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(805m);
    }

    [Fact]
    public async Task AsCategory_ImportedExpense_ChangesOnlyTheCategory()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        (int connectionId, int bankCapital) = await SeedManagedConnectionAsync(userId, 850m);
        (int first, int second) = await GetCategoryIdsAsync(CategoryType.Expenses);
        string externalId = NewExternalId();
        int notificationId = await SeedNotificationAsync(userId, connectionId, externalId, BankTransactionDirection.Outgoing, 150m, BankImportStatus.Imported, "Silpo");
        await SeedExpenseAsync(userId, bankCapital, externalId, 150m, first);

        // Act
        HttpResponseMessage response = await user.PostAsJsonAsync($"/api/bank-notifications/{notificationId}/as-category", new { categoryId = second });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(850m);
        using IServiceScope scope = CreateDbScope();
        Expense stored = await scope.ServiceProvider.GetRequiredService<DeedDbContext>().Expenses.SingleAsync(e => e.BankExternalId == externalId);
        stored.CategoryId.Should().Be(second);
        stored.Amount.Should().Be(150m);
        (await scope.ServiceProvider.GetRequiredService<DeedDbContext>().BankRules.CountAsync(r => r.CreatedBy == userId)).Should().Be(0);
    }

    [Fact]
    public async Task LockCategory_ByAPartOfTheText_SavesTheRuleChangesPastRowsAndCatchesTheNextOne()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        string key = $"{Guid.NewGuid():N}{Guid.NewGuid():N}";
        string account = $"acc{Guid.NewGuid():N}"[..20];
        (int connectionId, int bankCapital) = await SeedManagedConnectionAsync(userId, 1000m, webhookKey: key, account: account);
        (int wrong, int right) = await GetCategoryIdsAsync(CategoryType.Expenses);
        string first = NewExternalId();
        string second = NewExternalId();
        string other = NewExternalId();
        await SeedNotificationAsync(userId, connectionId, first, BankTransactionDirection.Outgoing, 100m, BankImportStatus.Imported, "Silpo market 12");
        await SeedNotificationAsync(userId, connectionId, second, BankTransactionDirection.Outgoing, 60m, BankImportStatus.Imported, "SILPO Kyiv 3");
        await SeedNotificationAsync(userId, connectionId, other, BankTransactionDirection.Outgoing, 40m, BankImportStatus.Imported, "Atb");
        await SeedExpenseAsync(userId, bankCapital, first, 100m, wrong);
        await SeedExpenseAsync(userId, bankCapital, second, 60m, wrong);
        await SeedExpenseAsync(userId, bankCapital, other, 40m, wrong);
        int expenseId = await ExpenseIdAsync(first);

        // Act
        HttpResponseMessage response = await user.PostAsJsonAsync("/api/bank-rules/category", new { expenseId, categoryId = right, text = "silpo", convertPast = true });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<int>()).Should().Be(2);
        BankRuleResponse rule = (await user.GetFromJsonAsync<List<BankRuleResponse>>("/api/bank-rules"))!.Should().ContainSingle().Subject;
        rule.Counterparty.Should().Be("silpo");
        rule.CategoryId.Should().Be(right);
        (await CategoryOfAsync(first)).Should().Be(right);
        (await CategoryOfAsync(second)).Should().Be(right);
        (await CategoryOfAsync(other)).Should().Be(wrong);
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(1000m);

        // Act
        HttpResponseMessage webhook = await PostWebhookAsync(key, account, Guid.NewGuid().ToString("N")[..12], -2500, "Silpo Lviv");

        // Assert
        webhook.StatusCode.Should().Be(HttpStatusCode.OK);
        using IServiceScope scope = CreateDbScope();
        Expense caught = await scope.ServiceProvider.GetRequiredService<DeedDbContext>().Expenses
            .Where(e => e.CreatedBy == userId && e.Amount == 25m)
            .SingleAsync();
        caught.CategoryId.Should().Be(right);
    }

    [Fact]
    public async Task LockCategory_TextThatIsNotInTheTransaction_IsRejectedAndNothingChanges()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        (int connectionId, int bankCapital) = await SeedManagedConnectionAsync(userId, 900m);
        (int wrong, int right) = await GetCategoryIdsAsync(CategoryType.Expenses);
        string externalId = NewExternalId();
        await SeedNotificationAsync(userId, connectionId, externalId, BankTransactionDirection.Outgoing, 100m, BankImportStatus.Imported, "Silpo");
        await SeedExpenseAsync(userId, bankCapital, externalId, 100m, wrong);
        int expenseId = await ExpenseIdAsync(externalId);

        foreach (string text in new[] { "atb", "si", "123" })
        {
            // Act
            HttpResponseMessage response = await user.PostAsJsonAsync("/api/bank-rules/category", new { expenseId, categoryId = right, text });

            // Assert
            response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await response.Content.ReadAsStringAsync()).Should().Contain("Bank.RuleTextNotInTransaction");
        }

        (await user.GetFromJsonAsync<List<BankRuleResponse>>("/api/bank-rules")).Should().BeEmpty();
        (await CategoryOfAsync(externalId)).Should().Be(wrong);
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(900m);
    }

    [Fact]
    public async Task LockCategory_MoreSpecificRuleWinsOverAShorterOne()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        string key = $"{Guid.NewGuid():N}{Guid.NewGuid():N}";
        string account = $"acc{Guid.NewGuid():N}"[..20];
        (int connectionId, int bankCapital) = await SeedManagedConnectionAsync(userId, 1000m, webhookKey: key, account: account);
        (int broad, int narrow) = await GetCategoryIdsAsync(CategoryType.Expenses);
        string externalId = NewExternalId();
        await SeedNotificationAsync(userId, connectionId, externalId, BankTransactionDirection.Outgoing, 100m, BankImportStatus.Imported, "Silpo market 12");
        await SeedExpenseAsync(userId, bankCapital, externalId, 100m, broad);
        int expenseId = await ExpenseIdAsync(externalId);
        await user.PostAsJsonAsync("/api/bank-rules/category", new { expenseId, categoryId = broad, text = "silpo" });
        await user.PostAsJsonAsync("/api/bank-rules/category", new { expenseId, categoryId = narrow, text = "silpo market" });

        // Act
        await PostWebhookAsync(key, account, Guid.NewGuid().ToString("N")[..12], -3000, "Silpo Market 5");
        await PostWebhookAsync(key, account, Guid.NewGuid().ToString("N")[..12], -7000, "Silpo Kyiv");

        // Assert
        (await user.GetFromJsonAsync<List<BankRuleResponse>>("/api/bank-rules"))!.Should().HaveCount(2);
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        (await db.Expenses.SingleAsync(e => e.CreatedBy == userId && e.Amount == 30m)).CategoryId.Should().Be(narrow);
        (await db.Expenses.SingleAsync(e => e.CreatedBy == userId && e.Amount == 70m)).CategoryId.Should().Be(broad);
    }

    [Fact]
    public async Task LockCategory_ExpenseOfAnotherUser_IsNotFoundAndNothingChanges()
    {
        // Arrange
        string ownerId = NewUserId("owner");
        HttpClient owner = ClientFor(ownerId);
        HttpClient stranger = ClientFor(NewUserId("stranger"));
        (int connectionId, int bankCapital) = await SeedManagedConnectionAsync(ownerId, 900m);
        (int wrong, int right) = await GetCategoryIdsAsync(CategoryType.Expenses);
        string externalId = NewExternalId();
        await SeedNotificationAsync(ownerId, connectionId, externalId, BankTransactionDirection.Outgoing, 100m, BankImportStatus.Imported, "Silpo");
        await SeedExpenseAsync(ownerId, bankCapital, externalId, 100m, wrong);
        int expenseId = await ExpenseIdAsync(externalId);

        // Act
        HttpResponseMessage response = await stranger.PostAsJsonAsync("/api/bank-rules/category", new { expenseId, categoryId = right, text = "silpo", convertPast = true });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await owner.GetFromJsonAsync<List<BankRuleResponse>>("/api/bank-rules")).Should().BeEmpty();
        (await CategoryOfAsync(externalId)).Should().Be(wrong);
    }

    [Fact]
    public async Task AsCategory_RowThatIsAlreadyATransfer_IsRejectedAndNothingChanges()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int salary = await ApiHelpers.CreateCapitalAsync(user, "UAH", 30000m);
        (int connectionId, int bankCapital) = await SeedManagedConnectionAsync(userId, 1000m);
        (int category, _) = await GetCategoryIdsAsync(CategoryType.Incomes);
        int notificationId = await SeedNotificationAsync(userId, connectionId, NewExternalId(), BankTransactionDirection.Incoming, 30000m, BankImportStatus.Pending);
        await user.PostAsJsonAsync($"/api/bank-notifications/{notificationId}/as-transfer", new { capitalId = salary });

        // Act
        HttpResponseMessage response = await user.PostAsJsonAsync($"/api/bank-notifications/{notificationId}/as-category", new { categoryId = category, rememberRule = true });

        // Assert
        response.IsSuccessStatusCode.Should().BeFalse();
        (await response.Content.ReadAsStringAsync()).Should().Contain("Bank.NotConvertible");
        (await ApiHelpers.GetCapitalAsync(user, salary)).Balance.Should().Be(0m);
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(31000m);
        (await user.GetFromJsonAsync<List<BankRuleResponse>>("/api/bank-rules")).Should().BeEmpty();
        using IServiceScope scope = CreateDbScope();
        (await scope.ServiceProvider.GetRequiredService<DeedDbContext>().Transfers.CountAsync(t => t.CreatedBy == userId)).Should().Be(1);
    }

    [Fact]
    public async Task AsCategory_CategoryOfTheOtherType_IsRejectedAndTheRowStaysPending()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        (int connectionId, int bankCapital) = await SeedManagedConnectionAsync(userId, 1000m);
        (int incomeCategory, _) = await GetCategoryIdsAsync(CategoryType.Incomes);
        int notificationId = await SeedNotificationAsync(userId, connectionId, NewExternalId(), BankTransactionDirection.Outgoing, 150m, BankImportStatus.Pending, "Silpo");

        // Act
        HttpResponseMessage response = await user.PostAsJsonAsync($"/api/bank-notifications/{notificationId}/as-category", new { categoryId = incomeCategory, rememberRule = true });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(1000m);
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        (await db.BankNotifications.SingleAsync(n => n.Id == notificationId)).ImportStatus.Should().Be(BankImportStatus.Pending);
        (await db.BankRules.CountAsync(r => r.CreatedBy == userId)).Should().Be(0);
    }

    [Fact]
    public async Task AsDebt_PendingOutgoing_CreatesALentDebtMovesTheBankBalanceOnceAndCannotBeRepeated()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        (int connectionId, int bankCapital) = await SeedManagedConnectionAsync(userId, 1000m);
        string externalId = NewExternalId();
        int notificationId = await SeedNotificationAsync(userId, connectionId, externalId, BankTransactionDirection.Outgoing, 400m, BankImportStatus.Pending, "Ivan Petrenko");

        // Act
        HttpResponseMessage response = await user.PostAsJsonAsync($"/api/bank-notifications/{notificationId}/as-debt", new { });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<int>()).Should().Be(1);
        DebtResponse debt = (await user.GetFromJsonAsync<List<DebtResponse>>("/api/debts"))!.Should().ContainSingle().Subject;
        debt.Direction.Should().Be("Lent");
        debt.Amount.Should().Be(400m);
        debt.Currency.Should().Be("UAH");
        debt.Source.Should().Be("Me");
        debt.Recipient.Should().Be("Ivan Petrenko");
        debt.IsPaid.Should().BeFalse();
        debt.IsBankLinked.Should().BeTrue();
        debt.CapitalId.Should().Be(bankCapital);
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(600m);
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            (await db.BankNotifications.SingleAsync(n => n.Id == notificationId)).ImportStatus.Should().Be(BankImportStatus.Imported);
            (await db.Debts.SingleAsync(d => d.CreatedBy == userId)).BankExternalId.Should().Be(externalId);
            (await db.Expenses.CountAsync(e => e.CreatedBy == userId)).Should().Be(0);
        }

        // Act
        HttpResponseMessage again = await user.PostAsJsonAsync($"/api/bank-notifications/{notificationId}/as-debt", new { });

        // Assert
        again.IsSuccessStatusCode.Should().BeFalse();
        (await user.GetFromJsonAsync<List<DebtResponse>>("/api/debts")).Should().ContainSingle();
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(600m);
    }

    [Fact]
    public async Task AsDebt_AlreadyImportedExpense_IsReplacedByTheDebtWithoutChangingTheBalance()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        (int connectionId, int bankCapital) = await SeedManagedConnectionAsync(userId, 600m);
        (int category, _) = await GetCategoryIdsAsync(CategoryType.Expenses);
        string externalId = NewExternalId();
        int notificationId = await SeedNotificationAsync(userId, connectionId, externalId, BankTransactionDirection.Outgoing, 400m, BankImportStatus.Imported, "Ivan Petrenko");
        await SeedExpenseAsync(userId, bankCapital, externalId, 400m, category);

        // Act
        HttpResponseMessage response = await user.PostAsJsonAsync($"/api/bank-notifications/{notificationId}/as-debt", new { });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(600m);
        (await user.GetFromJsonAsync<List<DebtResponse>>("/api/debts")).Should().ContainSingle().Which.Direction.Should().Be("Lent");
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        (await db.Expenses.CountAsync(e => e.CreatedBy == userId)).Should().Be(0);
        (await db.Expenses.IgnoreQueryFilters().SingleAsync(e => e.BankExternalId == externalId)).IsDeleted.Should().BeTrue();
        (await db.BankNotifications.SingleAsync(n => n.Id == notificationId)).ImportStatus.Should().Be(BankImportStatus.Imported);
    }

    [Fact]
    public async Task AsDebt_NotificationOfAnotherUser_IsRejectedAndNothingChanges()
    {
        // Arrange
        string ownerId = NewUserId("owner");
        HttpClient owner = ClientFor(ownerId);
        HttpClient stranger = ClientFor(NewUserId("stranger"));
        (int connectionId, int bankCapital) = await SeedManagedConnectionAsync(ownerId, 1000m);
        int notificationId = await SeedNotificationAsync(ownerId, connectionId, NewExternalId(), BankTransactionDirection.Outgoing, 400m, BankImportStatus.Pending, "Ivan Petrenko");

        // Act
        HttpResponseMessage response = await stranger.PostAsJsonAsync($"/api/bank-notifications/{notificationId}/as-debt", new { rememberRule = true });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ApiHelpers.GetCapitalAsync(owner, bankCapital)).Balance.Should().Be(1000m);
        (await owner.GetFromJsonAsync<List<DebtResponse>>("/api/debts")).Should().BeEmpty();
        (await stranger.GetFromJsonAsync<List<BankRuleResponse>>("/api/bank-rules")).Should().BeEmpty();
        using IServiceScope scope = CreateDbScope();
        (await scope.ServiceProvider.GetRequiredService<DeedDbContext>().BankNotifications.SingleAsync(n => n.Id == notificationId)).ImportStatus.Should().Be(BankImportStatus.Pending);
    }

    [Fact]
    public async Task DebtRule_NextIncomingWebhookItemFromTheSamePersonBecomesABorrowedDebt()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        string key = $"{Guid.NewGuid():N}{Guid.NewGuid():N}";
        string account = $"acc{Guid.NewGuid():N}"[..20];
        (int connectionId, int bankCapital) = await SeedManagedConnectionAsync(userId, 1000m, webhookKey: key, account: account);
        int notificationId = await SeedNotificationAsync(userId, connectionId, NewExternalId(), BankTransactionDirection.Incoming, 250m, BankImportStatus.Pending, "Ivan Petrenko");
        await user.PostAsJsonAsync($"/api/bank-notifications/{notificationId}/as-debt", new { rememberRule = true });

        BankRuleResponse rule = (await user.GetFromJsonAsync<List<BankRuleResponse>>("/api/bank-rules"))!.Should().ContainSingle().Subject;
        rule.Action.Should().Be("Debt");
        rule.CapitalId.Should().BeNull();
        rule.CategoryId.Should().BeNull();
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(1250m);

        // Act
        HttpResponseMessage webhook = await PostWebhookAsync(key, account, Guid.NewGuid().ToString("N")[..12], 10000, "Ivan Petrenko");

        // Assert
        webhook.StatusCode.Should().Be(HttpStatusCode.OK);
        List<DebtResponse> debts = (await user.GetFromJsonAsync<List<DebtResponse>>("/api/debts"))!;
        debts.Should().HaveCount(2);
        debts.Should().OnlyContain(d => d.Direction == "Borrowed" && d.Source == "Ivan Petrenko" && d.Recipient == "Me");
        debts.Select(d => d.Amount).Should().BeEquivalentTo(new[] { 250m, 100m });
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(1350m);
        using IServiceScope scope = CreateDbScope();
        (await scope.ServiceProvider.GetRequiredService<DeedDbContext>().Incomes.CountAsync(i => i.CreatedBy == userId)).Should().Be(0);
    }

    [Fact]
    public async Task DebtRule_OutgoingItemOfTheSamePerson_IsNotAffectedByAnIncomingRule()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        string key = $"{Guid.NewGuid():N}{Guid.NewGuid():N}";
        string account = $"acc{Guid.NewGuid():N}"[..20];
        (int connectionId, int bankCapital) = await SeedManagedConnectionAsync(userId, 1000m, webhookKey: key, account: account);
        int notificationId = await SeedNotificationAsync(userId, connectionId, NewExternalId(), BankTransactionDirection.Incoming, 250m, BankImportStatus.Pending, "Ivan Petrenko");
        await user.PostAsJsonAsync($"/api/bank-notifications/{notificationId}/as-debt", new { rememberRule = true });

        // Act
        HttpResponseMessage webhook = await PostWebhookAsync(key, account, Guid.NewGuid().ToString("N")[..12], -3000, "Ivan Petrenko");

        // Assert
        webhook.StatusCode.Should().Be(HttpStatusCode.OK);
        (await user.GetFromJsonAsync<List<DebtResponse>>("/api/debts")).Should().ContainSingle();
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(1220m);
        using IServiceScope scope = CreateDbScope();
        (await scope.ServiceProvider.GetRequiredService<DeedDbContext>().Expenses.CountAsync(e => e.CreatedBy == userId)).Should().Be(1);
    }

    [Fact]
    public async Task ConvertPast_ToDebt_ConvertsEveryMatchingImportedExpenseAndLeavesOtherPeopleAlone()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        (int connectionId, int bankCapital) = await SeedManagedConnectionAsync(userId, 500m);
        (int category, _) = await GetCategoryIdsAsync(CategoryType.Expenses);
        string idA = NewExternalId();
        string idB = NewExternalId();
        string idOther = NewExternalId();
        int current = await SeedNotificationAsync(userId, connectionId, NewExternalId(), BankTransactionDirection.Outgoing, 100m, BankImportStatus.Pending, "Ivan Petrenko");
        await SeedNotificationAsync(userId, connectionId, idA, BankTransactionDirection.Outgoing, 100m, BankImportStatus.Imported, "Ivan Petrenko");
        await SeedNotificationAsync(userId, connectionId, idB, BankTransactionDirection.Outgoing, 200m, BankImportStatus.Imported, "ivan petrenko");
        await SeedNotificationAsync(userId, connectionId, idOther, BankTransactionDirection.Outgoing, 50m, BankImportStatus.Imported, "Silpo");
        await SeedExpenseAsync(userId, bankCapital, idA, 100m, category);
        await SeedExpenseAsync(userId, bankCapital, idB, 200m, category);
        await SeedExpenseAsync(userId, bankCapital, idOther, 50m, category);

        // Act
        HttpResponseMessage response = await user.PostAsJsonAsync($"/api/bank-notifications/{current}/as-debt", new { rememberRule = true, convertPast = true });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<int>()).Should().Be(3);
        (await user.GetFromJsonAsync<List<DebtResponse>>("/api/debts"))!.Select(d => d.Amount).Should().BeEquivalentTo(new[] { 100m, 100m, 200m });
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(400m);
        using IServiceScope scope = CreateDbScope();
        List<Expense> expenses = await scope.ServiceProvider.GetRequiredService<DeedDbContext>().Expenses.Where(e => e.CreatedBy == userId).ToListAsync();
        expenses.Should().ContainSingle().Which.BankExternalId.Should().Be(idOther);
    }

    [Fact]
    public async Task DeletingABankDebt_ReopensTheBankRowAndLeavesTheBalanceAlone()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        (int connectionId, int bankCapital) = await SeedManagedConnectionAsync(userId, 1000m);
        int notificationId = await SeedNotificationAsync(userId, connectionId, NewExternalId(), BankTransactionDirection.Outgoing, 400m, BankImportStatus.Pending, "Ivan Petrenko");
        await user.PostAsJsonAsync($"/api/bank-notifications/{notificationId}/as-debt", new { });
        int debtId = (await user.GetFromJsonAsync<List<DebtResponse>>("/api/debts"))!.Single().Id;

        // Act
        HttpResponseMessage delete = await user.DeleteAsync($"/api/debts/{debtId}");

        // Assert
        delete.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await user.GetFromJsonAsync<List<DebtResponse>>("/api/debts")).Should().BeEmpty();
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(600m);
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        Debt stored = await db.Debts.IgnoreQueryFilters().SingleAsync(d => d.Id == debtId);
        stored.IsDeleted.Should().BeTrue();
        stored.BankExternalId.Should().BeNull();
        (await db.BankNotifications.SingleAsync(n => n.Id == notificationId)).ImportStatus.Should().Be(BankImportStatus.Pending);
    }

    [Fact]
    public async Task BankDebt_AmountCannotBeEditedButTheNoteCan()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        (int connectionId, int bankCapital) = await SeedManagedConnectionAsync(userId, 1000m);
        int notificationId = await SeedNotificationAsync(userId, connectionId, NewExternalId(), BankTransactionDirection.Outgoing, 400m, BankImportStatus.Pending, "Ivan Petrenko");
        await user.PostAsJsonAsync($"/api/bank-notifications/{notificationId}/as-debt", new { });
        DebtResponse debt = (await user.GetFromJsonAsync<List<DebtResponse>>("/api/debts"))!.Single();

        // Act
        HttpResponseMessage rejected = await user.PutAsJsonAsync($"/api/debts/{debt.Id}", UpdateBody(debt, amount: 999m, note: "changed"));

        // Assert
        rejected.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await rejected.Content.ReadAsStringAsync()).Should().Contain("Debt.BankLinked");
        DebtResponse unchanged = (await user.GetFromJsonAsync<List<DebtResponse>>("/api/debts"))!.Single();
        unchanged.Amount.Should().Be(400m);
        unchanged.Note.Should().BeNull();

        // Act
        HttpResponseMessage accepted = await user.PutAsJsonAsync($"/api/debts/{debt.Id}", UpdateBody(debt, amount: 400m, note: "Back by Friday"));

        // Assert
        accepted.IsSuccessStatusCode.Should().BeTrue();
        (await user.GetFromJsonAsync<List<DebtResponse>>("/api/debts"))!.Single().Note.Should().Be("Back by Friday");
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(600m);
    }

    [Fact]
    public async Task BankLentDebt_PaidBackIntoAManualCapital_AddsTheMoneyThereAndNotToTheManagedCapital()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int wallet = await ApiHelpers.CreateCapitalAsync(user, "UAH", 50m);
        (int connectionId, int bankCapital) = await SeedManagedConnectionAsync(userId, 1000m);
        int notificationId = await SeedNotificationAsync(userId, connectionId, NewExternalId(), BankTransactionDirection.Outgoing, 400m, BankImportStatus.Pending, "Ivan Petrenko");
        await user.PostAsJsonAsync($"/api/bank-notifications/{notificationId}/as-debt", new { });
        DebtResponse debt = (await user.GetFromJsonAsync<List<DebtResponse>>("/api/debts"))!.Single();

        // Act
        HttpResponseMessage toManaged = await user.PutAsJsonAsync($"/api/debts/{debt.Id}", UpdateBody(debt, isPaid: true, payInto: bankCapital));

        // Assert
        toManaged.IsSuccessStatusCode.Should().BeFalse();
        (await user.GetFromJsonAsync<List<DebtResponse>>("/api/debts"))!.Single().IsPaid.Should().BeFalse();
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(600m);

        // Act
        HttpResponseMessage toWallet = await user.PutAsJsonAsync($"/api/debts/{debt.Id}", UpdateBody(debt, isPaid: true, payInto: wallet));

        // Assert
        toWallet.IsSuccessStatusCode.Should().BeTrue();
        (await user.GetFromJsonAsync<List<DebtResponse>>("/api/debts"))!.Single().IsPaid.Should().BeTrue();
        (await ApiHelpers.GetCapitalAsync(user, wallet)).Balance.Should().Be(450m);
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(600m);
    }

    private static object UpdateBody(
        DebtResponse debt,
        decimal? amount = null,
        string? note = null,
        bool isPaid = false,
        int? payInto = null)
        => new
        {
            item = debt.Item,
            amount = amount ?? debt.Amount,
            currency = debt.Currency,
            source = debt.Source,
            recipient = debt.Recipient,
            borrowedAt = debt.BorrowedAt,
            deadlineAt = debt.DeadlineAt,
            note,
            isPaid,
            payFromCapitalId = payInto
        };

    private async Task<(int First, int Second)> GetCategoryIdsAsync(CategoryType type)
    {
        using IServiceScope scope = CreateDbScope();
        List<int> ids = await scope.ServiceProvider.GetRequiredService<DeedDbContext>().Categories
            .Where(c => c.Type == type)
            .OrderBy(c => c.Id)
            .Select(c => c.Id)
            .Take(2)
            .ToListAsync();

        return (ids[0], ids[1]);
    }

    private async Task<string> GetExternalIdAsync(int notificationId)
    {
        using IServiceScope scope = CreateDbScope();

        return await scope.ServiceProvider.GetRequiredService<DeedDbContext>().BankNotifications
            .Where(n => n.Id == notificationId)
            .Select(n => n.ExternalId)
            .SingleAsync();
    }

    private async Task SeedExpenseAsync(
        string userId,
        int capitalId,
        string externalId,
        decimal amount,
        int categoryId)
    {
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();

        db.Expenses.Add(new Expense { Amount = amount, PaymentDate = DateTimeOffset.UtcNow.AddHours(-1), CategoryId = categoryId, CapitalId = capitalId, BankExternalId = externalId, CreatedBy = userId });
        await db.SaveChangesAsync();
    }

    private async Task<int> ExpenseIdAsync(string externalId)
    {
        using IServiceScope scope = CreateDbScope();

        return await scope.ServiceProvider.GetRequiredService<DeedDbContext>().Expenses
            .Where(e => e.BankExternalId == externalId)
            .Select(e => e.Id)
            .SingleAsync();
    }

    private async Task<int> CategoryOfAsync(string externalId)
    {
        using IServiceScope scope = CreateDbScope();

        return await scope.ServiceProvider.GetRequiredService<DeedDbContext>().Expenses
            .Where(e => e.BankExternalId == externalId)
            .Select(e => e.CategoryId)
            .SingleAsync();
    }

    private static string NewExternalId() => $"mono:{Guid.NewGuid():N}"[..20];

    private async Task<(int ConnectionId, int CapitalId)> SeedManagedConnectionAsync(
        string userId,
        decimal balance,
        string? webhookKey = null,
        string? account = null)
    {
        HttpClient user = ClientFor(userId);
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", balance, $"Mono {Guid.NewGuid():N}"[..14]);

        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        BankConnection connection = new()
        {
            Provider = BankProvider.Monobank,
            EncryptedToken = "not-a-real-token",
            AccountIban = $"UA{Guid.NewGuid():N}"[..29],
            ProviderAccountId = account ?? "account",
            WebhookKey = webhookKey,
            Label = "Mono",
            Currency = "UAH",
            CapitalId = capitalId,
            AutoImport = true,
            Status = BankConnectionStatus.Active,
            LastSyncAt = DateTimeOffset.UtcNow,
            CreatedBy = userId
        };
        db.BankConnections.Add(connection);
        await db.SaveChangesAsync();

        Capital capital = await db.Capitals.SingleAsync(c => c.Id == capitalId);
        capital.IsManaged = true;
        capital.BankConnectionId = connection.Id;
        await db.SaveChangesAsync();

        return (connection.Id, capitalId);
    }

    private async Task<string> AccountOfAsync(int connectionId)
    {
        using IServiceScope scope = CreateDbScope();
        BankConnection connection = await scope.ServiceProvider.GetRequiredService<DeedDbContext>().BankConnections.AsNoTracking().SingleAsync(c => c.Id == connectionId);

        return connection.ProviderAccountId!;
    }

    private async Task<int> SeedNotificationAsync(
        string userId,
        int connectionId,
        string externalId,
        BankTransactionDirection direction,
        decimal amount,
        BankImportStatus status,
        string counterparty = Counterparty)
    {
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        BankNotification notification = new()
        {
            Kind = BankNotificationKind.Transaction,
            Direction = direction,
            Type = BankTransactionType.Transfer,
            ExternalId = externalId,
            Amount = amount,
            Currency = "UAH",
            Counterparty = counterparty,
            OccurredAt = DateTimeOffset.UtcNow.AddMinutes(-30),
            BankConnectionId = connectionId,
            ImportStatus = status,
            CreatedBy = userId
        };

        db.BankNotifications.Add(notification);
        await db.SaveChangesAsync();

        return notification.Id;
    }

    private async Task SeedIncomeAsync(
        string userId,
        int capitalId,
        string externalId,
        decimal amount)
    {
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        int categoryId = await db.Categories.Where(c => c.Type == CategoryType.Incomes).Select(c => c.Id).FirstAsync();

        db.Incomes.Add(new Income { Amount = amount, PaymentDate = DateTimeOffset.UtcNow.AddHours(-1), CategoryId = categoryId, CapitalId = capitalId, BankExternalId = externalId, CreatedBy = userId });
        await db.SaveChangesAsync();
    }

    private Task<HttpResponseMessage> PostWebhookAsync(
        string key,
        string account,
        string id,
        long minorAmount,
        string counterparty = Counterparty)
    {
        string json = JsonSerializer.Serialize(new
        {
            type = "StatementItem",
            data = new
            {
                account,
                statementItem = new
                {
                    id,
                    time = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                    description = $"From: {counterparty}",
                    counterName = counterparty,
                    amount = minorAmount,
                    currencyCode = 980
                }
            }
        });

        return Client.PostAsync($"/api/bank-webhooks/monobank?key={key}", new StringContent(json, Encoding.UTF8, "application/json"));
    }
}
