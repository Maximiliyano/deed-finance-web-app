using System.Net;
using System.Net.Http.Json;
using Deed.Application.BankContacts.Responses;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Infrastructure.Persistence;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Deed.Tests.Integration.Endpoints.Bank;

public sealed class BankContactReapplyEndpointTests(DeedApiFactory factory)
    : IntegrationTest(factory, "api/bank-contacts/reapply")
{
    private const string Route = "/api/bank-contacts/reapply";

    [Fact]
    public async Task OwnTransfer_DryRunChangesNothingAndTheRealRunKeepsEveryBalance()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        await ApiHelpers.CreateBankContactAsync(user, "My cards", "Ask", true, ("Card", "1234"), ("Card", "5678"));
        (int privatCapital, int privatConnection) = await SeedAccountAsync(user, userId, 0m);
        (int monoCapital, int monoConnection) = await SeedAccountAsync(user, userId, 20100m);
        string outgoing = NewExternalId();
        string incoming = NewExternalId();
        await SeedRowAsync(userId, privatConnection, outgoing, BankTransactionDirection.Outgoing, 20000m, "Переказ на картку *5678", BankImportStatus.Imported, 120);
        await SeedRowAsync(userId, monoConnection, incoming, BankTransactionDirection.Incoming, 20000m, "Переказ з картки *1234", BankImportStatus.Imported, 115);
        await SeedExpenseAsync(userId, privatCapital, outgoing, 20000m, await CategoryAsync(CategoryType.Expenses));
        await SeedIncomeAsync(userId, monoCapital, incoming, 20000m, await CategoryAsync(CategoryType.Incomes));

        // Act
        BankContactReapplyResponse preview = await ReapplyAsync(user, dryRun: true);

        // Assert
        preview.DryRun.Should().BeTrue();
        BankContactReapplyItemResponse planned = preview.Items.Should().ContainSingle().Subject;
        planned.Kind.Should().Be("OwnTransfer");
        planned.Outcome.Should().Be("Planned");
        planned.Amount.Should().Be(20000m);
        (await ApiHelpers.GetCapitalAsync(user, privatCapital)).Balance.Should().Be(0m);
        (await ApiHelpers.GetCapitalAsync(user, monoCapital)).Balance.Should().Be(20100m);
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            (await db.Transfers.CountAsync(t => t.CreatedBy == userId)).Should().Be(0);
            (await db.Expenses.CountAsync(e => e.CreatedBy == userId)).Should().Be(1);
            (await db.Incomes.CountAsync(i => i.CreatedBy == userId)).Should().Be(1);
        }

        // Act
        BankContactReapplyResponse applied = await ReapplyAsync(user, dryRun: false);

        // Assert
        applied.Applied.Should().Be(1);
        applied.Items.Should().ContainSingle(i => i.Outcome == "Applied");
        (await ApiHelpers.GetCapitalAsync(user, privatCapital)).Balance.Should().Be(0m);
        (await ApiHelpers.GetCapitalAsync(user, monoCapital)).Balance.Should().Be(20100m);
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            Transfer transfer = await db.Transfers.SingleAsync(t => t.CreatedBy == userId);
            transfer.SourceCapitalId.Should().Be(privatCapital);
            transfer.DestinationCapitalId.Should().Be(monoCapital);
            transfer.Amount.Should().Be(20000m);
            transfer.BankExternalId.Should().Be(outgoing);
            transfer.PairedExternalId.Should().Be(incoming);
            (await db.Expenses.CountAsync(e => e.CreatedBy == userId)).Should().Be(0);
            (await db.Incomes.CountAsync(i => i.CreatedBy == userId)).Should().Be(0);
            (await db.Expenses.IgnoreQueryFilters().SingleAsync(e => e.BankExternalId == outgoing)).IsDeleted.Should().BeTrue();
            (await db.BankNotifications.CountAsync(n => n.CreatedBy == userId && n.ImportStatus == BankImportStatus.Imported)).Should().Be(2);
        }

        // Act
        BankContactReapplyResponse again = await ReapplyAsync(user, dryRun: false);

        // Assert
        again.Items.Should().BeEmpty();
        (await ApiHelpers.GetCapitalAsync(user, privatCapital)).Balance.Should().Be(0m);
        (await ApiHelpers.GetCapitalAsync(user, monoCapital)).Balance.Should().Be(20100m);
        using IServiceScope check = CreateDbScope();
        (await check.ServiceProvider.GetRequiredService<DeedDbContext>().Transfers.CountAsync(t => t.CreatedBy == userId)).Should().Be(1);
    }

    [Fact]
    public async Task OwnTransfer_TwoPossibleOtherSides_ChangesNothingAndAsksYou()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        await ApiHelpers.CreateBankContactAsync(user, "My cards", "Ask", true, ("Card", "1234"), ("Card", "5678"));
        (int privatCapital, int privatConnection) = await SeedAccountAsync(user, userId, 0m);
        (int monoCapital, int monoConnection) = await SeedAccountAsync(user, userId, 40100m);
        string outgoing = NewExternalId();
        string firstIn = NewExternalId();
        string secondIn = NewExternalId();
        await SeedRowAsync(userId, privatConnection, outgoing, BankTransactionDirection.Outgoing, 20000m, "Переказ на картку *5678", BankImportStatus.Imported, 120);
        await SeedRowAsync(userId, monoConnection, firstIn, BankTransactionDirection.Incoming, 20000m, "Переказ з картки *1234", BankImportStatus.Imported, 118);
        await SeedRowAsync(userId, monoConnection, secondIn, BankTransactionDirection.Incoming, 20000m, "Переказ з картки *1234", BankImportStatus.Imported, 116);
        await SeedExpenseAsync(userId, privatCapital, outgoing, 20000m, await CategoryAsync(CategoryType.Expenses));
        await SeedIncomeAsync(userId, monoCapital, firstIn, 20000m, await CategoryAsync(CategoryType.Incomes));
        await SeedIncomeAsync(userId, monoCapital, secondIn, 20000m, await CategoryAsync(CategoryType.Incomes));

        // Act
        BankContactReapplyResponse result = await ReapplyAsync(user, dryRun: false);

        // Assert
        result.Applied.Should().Be(0);
        result.NeedsYou.Should().BeGreaterThan(0);
        result.Items.Should().OnlyContain(i => i.Outcome == "NeedsYou");
        (await ApiHelpers.GetCapitalAsync(user, privatCapital)).Balance.Should().Be(0m);
        (await ApiHelpers.GetCapitalAsync(user, monoCapital)).Balance.Should().Be(40100m);
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        (await db.Transfers.CountAsync(t => t.CreatedBy == userId)).Should().Be(0);
        (await db.Incomes.CountAsync(i => i.CreatedBy == userId)).Should().Be(2);
        (await db.Expenses.CountAsync(e => e.CreatedBy == userId)).Should().Be(1);
    }

    [Fact]
    public async Task Debt_LoanAndExactRepayment_BecomeAClosedDebtAndTheBalanceStaysTheSame()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int contactId = await ApiHelpers.CreateBankContactAsync(user, "Ivan Petrenko", "Debt", false, ("Card", "4321"));
        (int capitalId, int connectionId) = await SeedAccountAsync(user, userId, 1000m);
        string loan = NewExternalId();
        string repayment = NewExternalId();
        await SeedRowAsync(userId, connectionId, loan, BankTransactionDirection.Outgoing, 400m, "Ivan Petrenko *4321", BankImportStatus.Imported, 3 * 24 * 60);
        await SeedRowAsync(userId, connectionId, repayment, BankTransactionDirection.Incoming, 400m, "Ivan Petrenko *4321", BankImportStatus.Imported, 24 * 60);
        await SeedExpenseAsync(userId, capitalId, loan, 400m, await CategoryAsync(CategoryType.Expenses));
        await SeedIncomeAsync(userId, capitalId, repayment, 400m, await CategoryAsync(CategoryType.Incomes));

        // Act
        BankContactReapplyResponse result = await ReapplyAsync(user, dryRun: false);

        // Assert
        result.Items.Select(i => i.Kind).Should().Equal("Debt", "Repayment");
        result.Items.Should().OnlyContain(i => i.Outcome == "Applied");
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).Balance.Should().Be(1000m);
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        Debt debt = await db.Debts.SingleAsync(d => d.CreatedBy == userId);
        debt.Direction.Should().Be(DebtDirection.Lent);
        debt.Amount.Should().Be(400m);
        debt.ContactId.Should().Be(contactId);
        debt.BankExternalId.Should().Be(loan);
        debt.IsPaid.Should().BeTrue();
        debt.RepaidByExternalId.Should().Be(repayment);
        (await db.Expenses.CountAsync(e => e.CreatedBy == userId)).Should().Be(0);
        (await db.Incomes.CountAsync(i => i.CreatedBy == userId)).Should().Be(0);
    }

    [Fact]
    public async Task Debt_PartialRepayment_StaysAsItIsAndAsksYou()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        await ApiHelpers.CreateBankContactAsync(user, "Ivan Petrenko", "Debt", false, ("Card", "4321"));
        (int capitalId, int connectionId) = await SeedAccountAsync(user, userId, 700m);
        string loan = NewExternalId();
        string part = NewExternalId();
        await SeedRowAsync(userId, connectionId, loan, BankTransactionDirection.Outgoing, 400m, "Ivan Petrenko *4321", BankImportStatus.Imported, 3 * 24 * 60);
        await SeedRowAsync(userId, connectionId, part, BankTransactionDirection.Incoming, 100m, "Ivan Petrenko *4321", BankImportStatus.Imported, 24 * 60);
        await SeedExpenseAsync(userId, capitalId, loan, 400m, await CategoryAsync(CategoryType.Expenses));
        await SeedIncomeAsync(userId, capitalId, part, 100m, await CategoryAsync(CategoryType.Incomes));

        // Act
        BankContactReapplyResponse result = await ReapplyAsync(user, dryRun: false);

        // Assert
        result.Items.Select(i => i.Kind).Should().Equal("Debt", "NeedsYou");
        result.Items[1].Outcome.Should().Be("NeedsYou");
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).Balance.Should().Be(700m);
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        (await db.Debts.SingleAsync(d => d.CreatedBy == userId)).IsPaid.Should().BeFalse();
        (await db.Incomes.CountAsync(i => i.CreatedBy == userId && i.BankExternalId == part)).Should().Be(1);
    }

    [Fact]
    public async Task Debt_OldDebtWithoutAContact_IsLinkedAndThenClosedByTheRepayment()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int contactId = await ApiHelpers.CreateBankContactAsync(user, "Ivan Petrenko", "Debt", false, ("Card", "4321"));
        (int capitalId, int connectionId) = await SeedAccountAsync(user, userId, 1000m);
        string loan = NewExternalId();
        string repayment = NewExternalId();
        await SeedRowAsync(userId, connectionId, loan, BankTransactionDirection.Outgoing, 400m, "Ivan Petrenko *4321", BankImportStatus.Imported, 3 * 24 * 60);
        await SeedRowAsync(userId, connectionId, repayment, BankTransactionDirection.Incoming, 400m, "Ivan Petrenko *4321", BankImportStatus.Imported, 24 * 60);
        await SeedIncomeAsync(userId, capitalId, repayment, 400m, await CategoryAsync(CategoryType.Incomes));
        int debtId = await SeedDebtAsync(userId, capitalId, loan, 400m, DateTimeOffset.UtcNow.AddDays(-3));

        // Act
        BankContactReapplyResponse result = await ReapplyAsync(user, dryRun: false);

        // Assert
        result.Items.Select(i => i.Kind).Should().Equal("LinkDebt", "Repayment");
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).Balance.Should().Be(1000m);
        using IServiceScope scope = CreateDbScope();
        Debt debt = await scope.ServiceProvider.GetRequiredService<DeedDbContext>().Debts.SingleAsync(d => d.Id == debtId);
        debt.ContactId.Should().Be(contactId);
        debt.IsPaid.Should().BeTrue();
        debt.RepaidByExternalId.Should().Be(repayment);
    }

    [Fact]
    public async Task Gift_ImportedRowsMoveToTheGiftsCategoryWithoutChangingTheBalance()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        await ApiHelpers.CreateBankContactAsync(user, "Anna Shevchenko", "Gift", false, ("Card", "7777"));
        (int capitalId, int connectionId) = await SeedAccountAsync(user, userId, 700m);
        string gift = NewExternalId();
        await SeedRowAsync(userId, connectionId, gift, BankTransactionDirection.Outgoing, 300m, "Anna Shevchenko *7777", BankImportStatus.Imported, 60);
        int otherCategory = await CategoryAsync(CategoryType.Expenses, notNamed: "Gifts");
        await SeedExpenseAsync(userId, capitalId, gift, 300m, otherCategory);
        int giftsCategory = await CategoryAsync(CategoryType.Expenses, named: "Gifts");

        // Act
        BankContactReapplyResponse result = await ReapplyAsync(user, dryRun: false);

        // Assert
        result.Items.Should().ContainSingle(i => i.Kind == "Gift" && i.Outcome == "Applied");
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).Balance.Should().Be(700m);
        using (IServiceScope scope = CreateDbScope())
        {
            Expense expense = await scope.ServiceProvider.GetRequiredService<DeedDbContext>().Expenses.SingleAsync(e => e.BankExternalId == gift);
            expense.CategoryId.Should().Be(giftsCategory);
            expense.Amount.Should().Be(300m);
        }

        // Act
        BankContactReapplyResponse again = await ReapplyAsync(user, dryRun: false);

        // Assert
        again.Items.Should().BeEmpty();
    }

    [Fact]
    public async Task Rows_YouChoseByHandAndOtherUsersRows_AreNeverTouched()
    {
        // Arrange
        string aliceId = NewUserId("alice");
        string bobId = NewUserId("bob");
        HttpClient alice = ClientFor(aliceId);
        HttpClient bob = ClientFor(bobId);
        await ApiHelpers.CreateBankContactAsync(alice, "Anna Shevchenko", "Gift", false, ("Card", "7777"));
        (int aliceCapital, int aliceConnection) = await SeedAccountAsync(alice, aliceId, 500m);
        (int bobCapital, int bobConnection) = await SeedAccountAsync(bob, bobId, 500m);
        string chosen = NewExternalId();
        string bobs = NewExternalId();
        int expenseCategory = await CategoryAsync(CategoryType.Expenses, notNamed: "Gifts");
        await SeedRowAsync(aliceId, aliceConnection, chosen, BankTransactionDirection.Outgoing, 300m, "Anna Shevchenko *7777", BankImportStatus.Imported, 60, skipAutomation: true);
        await SeedRowAsync(bobId, bobConnection, bobs, BankTransactionDirection.Outgoing, 300m, "Anna Shevchenko *7777", BankImportStatus.Imported, 60);
        await SeedExpenseAsync(aliceId, aliceCapital, chosen, 300m, expenseCategory);
        await SeedExpenseAsync(bobId, bobCapital, bobs, 300m, expenseCategory);

        // Act
        BankContactReapplyResponse aliceResult = await ReapplyAsync(alice, dryRun: false);
        BankContactReapplyResponse bobResult = await ReapplyAsync(bob, dryRun: false);

        // Assert
        aliceResult.Items.Should().BeEmpty();
        bobResult.Items.Should().BeEmpty();
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        (await db.Expenses.Where(e => e.BankExternalId == chosen || e.BankExternalId == bobs).AllAsync(e => e.CategoryId == expenseCategory)).Should().BeTrue();
    }

    [Fact]
    public async Task NoContacts_ReturnsAnEmptyPlan()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);

        // Act
        BankContactReapplyResponse result = await ReapplyAsync(user, dryRun: false);

        // Assert
        result.Items.Should().BeEmpty();
        result.Planned.Should().Be(0);
    }

    private static async Task<BankContactReapplyResponse> ReapplyAsync(
        HttpClient client,
        bool dryRun)
    {
        HttpResponseMessage response = await client.PostAsync($"{Route}?dryRun={dryRun.ToString().ToLowerInvariant()}", null);
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        return (await response.Content.ReadFromJsonAsync<BankContactReapplyResponse>())!;
    }

    private static string NewExternalId() => $"mono:{Guid.NewGuid():N}"[..20];

    private async Task<int> CategoryAsync(
        CategoryType type,
        string? named = null,
        string? notNamed = null)
    {
        using IServiceScope scope = CreateDbScope();

        return await scope.ServiceProvider.GetRequiredService<DeedDbContext>().Categories
            .Where(c => c.Type == type && (named == null || c.Name == named) && (notNamed == null || c.Name != notNamed))
            .OrderBy(c => c.Id)
            .Select(c => c.Id)
            .FirstAsync();
    }

    private async Task<(int CapitalId, int ConnectionId)> SeedAccountAsync(
        HttpClient user,
        string userId,
        decimal balance)
    {
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", balance, $"Card {Guid.NewGuid():N}"[..14]);

        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        BankConnection connection = new()
        {
            Provider = BankProvider.Monobank,
            EncryptedToken = "not-a-real-token",
            AccountIban = $"UA{Guid.NewGuid():N}"[..29],
            ProviderAccountId = $"acc{Guid.NewGuid():N}"[..20],
            Label = "Card",
            Currency = "UAH",
            CapitalId = capitalId,
            AutoImport = true,
            Status = BankConnectionStatus.Active,
            LastSyncAt = DateTimeOffset.UtcNow,
            CreatedBy = userId
        };
        db.BankConnections.Add(connection);
        await db.SaveChangesAsync();

        return (capitalId, connection.Id);
    }

    private async Task SeedRowAsync(
        string userId,
        int connectionId,
        string externalId,
        BankTransactionDirection direction,
        decimal amount,
        string counterparty,
        BankImportStatus status,
        int minutesAgo,
        bool skipAutomation = false)
    {
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        db.BankNotifications.Add(new BankNotification
        {
            Kind = BankNotificationKind.Transaction,
            Direction = direction,
            Type = BankTransactionType.Transfer,
            ExternalId = externalId,
            Amount = amount,
            Currency = "UAH",
            Counterparty = counterparty,
            OccurredAt = DateTimeOffset.UtcNow.AddMinutes(-minutesAgo),
            BankConnectionId = connectionId,
            ImportStatus = status,
            SkipAutomation = skipAutomation,
            CreatedBy = userId
        });
        await db.SaveChangesAsync();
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

    private async Task SeedIncomeAsync(
        string userId,
        int capitalId,
        string externalId,
        decimal amount,
        int categoryId)
    {
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        db.Incomes.Add(new Income { Amount = amount, PaymentDate = DateTimeOffset.UtcNow.AddHours(-1), CategoryId = categoryId, CapitalId = capitalId, BankExternalId = externalId, CreatedBy = userId });
        await db.SaveChangesAsync();
    }

    private async Task<int> SeedDebtAsync(
        string userId,
        int capitalId,
        string externalId,
        decimal amount,
        DateTimeOffset borrowedAt)
    {
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        Debt debt = new()
        {
            Item = "Ivan Petrenko",
            Amount = amount,
            Currency = CurrencyType.UAH,
            Source = "Me",
            Recipient = "Ivan Petrenko",
            BorrowedAt = borrowedAt,
            Direction = DebtDirection.Lent,
            CapitalId = capitalId,
            BankExternalId = externalId,
            CreatedBy = userId
        };
        db.Debts.Add(debt);
        await db.SaveChangesAsync();

        return debt.Id;
    }
}
