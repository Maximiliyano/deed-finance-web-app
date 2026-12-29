using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Deed.Application.BankContacts.Responses;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Infrastructure.Persistence;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Deed.Tests.Integration.Endpoints.Bank;

public sealed class BankOwnTransferAndPeopleEndpointTests(DeedApiFactory factory)
    : IntegrationTest(factory, "api/bank-contacts")
{
    private const string Webhook = "/api/bank-webhooks/monobank";

    [Fact]
    public async Task OwnTransfer_SecondSideArrives_BecomesOneTransferAndNeverTwoIncomes()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        await CreateContactAsync(user, "My cards", "Ask", true, ("Card", "1234"), ("Card", "5678"));
        string key = NewKey();
        (int salaryCapital, string salaryAccount) = await SeedConnectionAsync(user, userId, key, 20000m);
        (int monoCapital, string monoAccount) = await SeedConnectionAsync(user, userId, key, 100m);
        string incomingId = NewId();
        string outgoingId = NewId();

        // Act
        HttpResponseMessage held = await PostAsync(key, Event(monoAccount, incomingId, 2000000, "Переказ з картки *5678"));

        // Assert
        held.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.GetCapitalAsync(user, monoCapital)).Balance.Should().Be(100m);
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            BankNotification waiting = await db.BankNotifications.SingleAsync(n => n.ExternalId == $"mono:{incomingId}");
            waiting.ImportStatus.Should().Be(BankImportStatus.Pending);
            waiting.HeldUntil.Should().NotBeNull();
            (await db.Incomes.CountAsync(i => i.CreatedBy == userId)).Should().Be(0);
            (await db.Transfers.CountAsync(t => t.CreatedBy == userId)).Should().Be(0);
        }

        // Act
        HttpResponseMessage paired = await PostAsync(key, Event(salaryAccount, outgoingId, -2000000, "Переказ на картку *1234"));

        // Assert
        paired.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.GetCapitalAsync(user, salaryCapital)).Balance.Should().Be(0m);
        (await ApiHelpers.GetCapitalAsync(user, monoCapital)).Balance.Should().Be(20100m);
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            Transfer transfer = await db.Transfers.SingleAsync(t => t.CreatedBy == userId);
            transfer.SourceCapitalId.Should().Be(salaryCapital);
            transfer.DestinationCapitalId.Should().Be(monoCapital);
            transfer.Amount.Should().Be(20000m);
            transfer.BankExternalId.Should().Be($"mono:{outgoingId}");
            transfer.PairedExternalId.Should().Be($"mono:{incomingId}");
            (await db.Incomes.CountAsync(i => i.CreatedBy == userId)).Should().Be(0);
            (await db.Expenses.CountAsync(e => e.CreatedBy == userId)).Should().Be(0);
            (await db.BankNotifications.CountAsync(n => n.CreatedBy == userId && n.ImportStatus == BankImportStatus.Imported)).Should().Be(2);
            (await db.BankNotifications.CountAsync(n => n.CreatedBy == userId && n.HeldUntil != null)).Should().Be(0);
        }

        // Act
        HttpResponseMessage repeated = await PostAsync(key, Event(salaryAccount, outgoingId, -2000000, "Переказ на картку *1234"));

        // Assert
        repeated.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.GetCapitalAsync(user, salaryCapital)).Balance.Should().Be(0m);
        (await ApiHelpers.GetCapitalAsync(user, monoCapital)).Balance.Should().Be(20100m);
        using IServiceScope check = CreateDbScope();
        (await check.ServiceProvider.GetRequiredService<DeedDbContext>().Transfers.CountAsync(t => t.CreatedBy == userId)).Should().Be(1);
    }

    [Fact]
    public async Task OwnTransfer_NoOtherSideBeforeTheHoldEnds_StaysPendingAndAsksWhereItWent()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        await CreateContactAsync(user, "My cards", "Ask", true, ("Card", "1234"), ("Card", "5678"));
        string key = NewKey();
        await SeedConnectionAsync(user, userId, key, 20000m);
        (int monoCapital, string monoAccount) = await SeedConnectionAsync(user, userId, key, 100m);
        string incomingId = NewId();
        await PostAsync(key, Event(monoAccount, incomingId, 2000000, "ÐŸÐµÑ€ÐµÐºÐ°Ð· Ð· ÐºÐ°Ñ€Ñ‚ÐºÐ¸ *5678"));
        (await ApiHelpers.GetCapitalAsync(user, monoCapital)).Balance.Should().Be(100m);

        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            BankNotification waiting = await db.BankNotifications.SingleAsync(n => n.ExternalId == $"mono:{incomingId}");
            waiting.ReviewReason.Should().Be(DomainErrors.Bank.WaitingForPair.Code);
            waiting.HeldUntil = DateTimeOffset.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        }

        // Act
        HttpResponseMessage next = await PostAsync(key, Event(monoAccount, NewId(), -5000, "Silpo"));

        // Assert
        next.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.GetCapitalAsync(user, monoCapital)).Balance.Should().Be(100m - 50m);
        using IServiceScope check = CreateDbScope();
        DeedDbContext verify = check.ServiceProvider.GetRequiredService<DeedDbContext>();
        (await verify.Incomes.CountAsync(i => i.CreatedBy == userId)).Should().Be(0);
        (await verify.Transfers.CountAsync(t => t.CreatedBy == userId)).Should().Be(0);
        BankNotification stillWaiting = await verify.BankNotifications.SingleAsync(n => n.ExternalId == $"mono:{incomingId}");
        stillWaiting.ImportStatus.Should().Be(BankImportStatus.Pending);
        stillWaiting.ReviewReason.Should().Be(DomainErrors.Bank.TransferNeedsAccount.Code);
    }
    [Fact]
    public async Task OwnTransfer_TwoPossibleOtherSides_ChangesNothingAndNeedsYou()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        await CreateContactAsync(user, "My cards", "Ask", true, ("Card", "1234"), ("Card", "5678"));
        string key = NewKey();
        (int firstCapital, string firstAccount) = await SeedConnectionAsync(user, userId, key, 20000m);
        (int secondCapital, string secondAccount) = await SeedConnectionAsync(user, userId, key, 20000m);
        (int targetCapital, string targetAccount) = await SeedConnectionAsync(user, userId, key, 0m);
        await PostAsync(key, Event(firstAccount, NewId(), -2000000, "Переказ на картку *1234"));
        await PostAsync(key, Event(secondAccount, NewId(), -2000000, "Переказ на картку *1234"));

        // Act
        HttpResponseMessage response = await PostAsync(key, Event(targetAccount, NewId(), 2000000, "Переказ з картки *5678"));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.GetCapitalAsync(user, targetCapital)).Balance.Should().Be(0m);
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        (await db.Transfers.CountAsync(t => t.CreatedBy == userId)).Should().Be(0);
        (await db.BankNotifications.CountAsync(n => n.CreatedBy == userId && n.Direction == BankTransactionDirection.Incoming && n.ImportStatus == BankImportStatus.Pending)).Should().Be(1);
        (await ApiHelpers.GetCapitalAsync(user, firstCapital)).Balance.Should().Be(20000m);
        (await ApiHelpers.GetCapitalAsync(user, secondCapital)).Balance.Should().Be(20000m);
        (await db.Expenses.CountAsync(e => e.CreatedBy == userId)).Should().Be(0);
        (await db.BankNotifications.CountAsync(n => n.CreatedBy == userId && n.Direction == BankTransactionDirection.Outgoing && n.ImportStatus == BankImportStatus.Pending && n.ReviewReason == DomainErrors.Bank.TransferNeedsAccount.Code)).Should().Be(2);
        (await db.BankNotifications.SingleAsync(n => n.CreatedBy == userId && n.Direction == BankTransactionDirection.Incoming)).ReviewReason.Should().Be(DomainErrors.Bank.PairAmbiguous.Code);
    }

    [Fact]
    public async Task Person_DebtContact_RecordsLoanAndEachRepaymentReducesItUntilItIsPaid()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int contactId = await CreateContactAsync(user, "Ivan Petrenko", "Debt", false, ("Card", "4321"));
        string key = NewKey();
        (int capitalId, string account) = await SeedConnectionAsync(user, userId, key, 1000m);

        // Act
        await PostAsync(key, Event(account, NewId(), -40000, "Ivan Petrenko *4321", secondsOffset: -300));

        // Assert
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).Balance.Should().Be(600m);
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            Debt debt = await db.Debts.SingleAsync(d => d.CreatedBy == userId);
            debt.Direction.Should().Be(DebtDirection.Lent);
            debt.Amount.Should().Be(400m);
            debt.ContactId.Should().Be(contactId);
            debt.IsPaid.Should().BeFalse();
            (await db.Expenses.CountAsync(e => e.CreatedBy == userId)).Should().Be(0);
        }

        // Act
        await PostAsync(key, Event(account, NewId(), 10000, "Ivan Petrenko *4321", secondsOffset: -200));

        // Assert
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).Balance.Should().Be(700m);
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            Debt reduced = await db.Debts.SingleAsync(d => d.CreatedBy == userId);
            reduced.IsPaid.Should().BeFalse();
            reduced.RepaidAmount.Should().Be(100m);
            (await db.Incomes.CountAsync(i => i.CreatedBy == userId)).Should().Be(0);
            (await db.BankNotifications.CountAsync(n => n.CreatedBy == userId && n.ImportStatus == BankImportStatus.Pending)).Should().Be(0);
        }

        // Act
        string repaymentId = NewId();
        await PostAsync(key, Event(account, repaymentId, 30000, "Ivan Petrenko *4321", secondsOffset: -100));

        // Assert
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).Balance.Should().Be(1000m);
        using IServiceScope check = CreateDbScope();
        DeedDbContext verify = check.ServiceProvider.GetRequiredService<DeedDbContext>();
        Debt closed = await verify.Debts.SingleAsync(d => d.CreatedBy == userId);
        closed.IsPaid.Should().BeTrue();
        closed.RepaidAmount.Should().Be(400m);
        closed.RepaidByExternalId.Should().Be($"mono:{repaymentId}");
        (await verify.Debts.CountAsync(d => d.CreatedBy == userId)).Should().Be(1);
        (await verify.Incomes.CountAsync(i => i.CreatedBy == userId)).Should().Be(0);
        (await verify.BankNotifications.CountAsync(n => n.CreatedBy == userId && n.ImportStatus == BankImportStatus.Pending)).Should().Be(0);

        // Act
        await PostAsync(key, Event(account, NewId(), -1000, "Silpo"));

        // Assert
        (await verify.Debts.CountAsync(d => d.CreatedBy == userId)).Should().Be(1);
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).Balance.Should().Be(990m);
    }

    [Fact]
    public async Task Person_BorrowedMoneyFromContact_RecordsBorrowedDebt()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        await CreateContactAsync(user, "Olena Koval", "Debt", false, ("Phone", "+380 67 123 45 67"));
        string key = NewKey();
        (int capitalId, string account) = await SeedConnectionAsync(user, userId, key, 100m);

        // Act
        await PostAsync(key, Event(account, NewId(), 25000, "Переказ від +380671234567"));

        // Assert
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).Balance.Should().Be(350m);
        using IServiceScope scope = CreateDbScope();
        Debt debt = await scope.ServiceProvider.GetRequiredService<DeedDbContext>().Debts.SingleAsync(d => d.CreatedBy == userId);
        debt.Direction.Should().Be(DebtDirection.Borrowed);
        debt.Source.Should().Be("Olena Koval");
        debt.Recipient.Should().Be("Me");
        debt.Amount.Should().Be(250m);
    }

    [Fact]
    public async Task Person_GiftContact_RecordsTheRowInTheGiftsCategory()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        await CreateContactAsync(user, "Anna Shevchenko", "Gift", false, ("Card", "7777"));
        string key = NewKey();
        (int capitalId, string account) = await SeedConnectionAsync(user, userId, key, 1000m);

        // Act
        await PostAsync(key, Event(account, NewId(), -30000, "Anna Shevchenko *7777", mcc: 4829));

        // Assert
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).Balance.Should().Be(700m);
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        Expense expense = await db.Expenses.Include(e => e.Category).SingleAsync(e => e.CreatedBy == userId);
        expense.Category!.Name.Should().Be("Gifts");
        expense.Amount.Should().Be(300m);
        (await db.Debts.CountAsync(d => d.CreatedBy == userId)).Should().Be(0);
    }

    [Fact]
    public async Task Person_AskContact_StaysPendingUntilYouChoose()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        await CreateContactAsync(user, "Petro Bondar", "Ask", false, ("Card", "9999"));
        string key = NewKey();
        (int capitalId, string account) = await SeedConnectionAsync(user, userId, key, 1000m);

        // Act
        await PostAsync(key, Event(account, NewId(), -30000, "Petro Bondar *9999"));

        // Assert
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).Balance.Should().Be(1000m);
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        (await db.BankNotifications.SingleAsync(n => n.CreatedBy == userId)).ImportStatus.Should().Be(BankImportStatus.Pending);
        (await db.Expenses.CountAsync(e => e.CreatedBy == userId)).Should().Be(0);
        (await db.Debts.CountAsync(d => d.CreatedBy == userId)).Should().Be(0);
    }

    [Fact]
    public async Task Person_ContactOfAnotherUser_NeverMatches()
    {
        // Arrange
        string aliceId = NewUserId("alice");
        string bobId = NewUserId("bob");
        HttpClient alice = ClientFor(aliceId);
        HttpClient bob = ClientFor(bobId);
        await CreateContactAsync(bob, "Ivan Petrenko", "Debt", false, ("Card", "4321"));
        string key = NewKey();
        (int capitalId, string account) = await SeedConnectionAsync(alice, aliceId, key, 1000m);

        // Act
        await PostAsync(key, Event(account, NewId(), -40000, "Ivan Petrenko *4321"));

        // Assert
        (await ApiHelpers.GetCapitalAsync(alice, capitalId)).Balance.Should().Be(600m);
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        (await db.Debts.CountAsync(d => d.CreatedBy == aliceId || d.CreatedBy == bobId)).Should().Be(0);
        (await db.Expenses.CountAsync(e => e.CreatedBy == aliceId)).Should().Be(1);
    }

    [Fact]
    public async Task Contacts_CrudValidationAndOwnership_AreEnforcedAndRejectedCallsChangeNothing()
    {
        // Arrange
        string aliceId = NewUserId("alice");
        string bobId = NewUserId("bob");
        HttpClient alice = ClientFor(aliceId);
        HttpClient bob = ClientFor(bobId);

        // Act
        int id = await CreateContactAsync(alice, "Ivan Petrenko", "Debt", false, ("Card", "5375 4141 0000 4321"), ("Phone", "0671234567"));
        List<BankContactResponse>? list = await alice.GetFromJsonAsync<List<BankContactResponse>>("/api/bank-contacts");

        // Assert
        BankContactResponse created = list!.Should().ContainSingle().Subject;
        created.Id.Should().Be(id);
        created.Identifiers.Should().BeEquivalentTo([new BankContactIdentifierResponse("Card", "4321"), new BankContactIdentifierResponse("Phone", "671234567")]);

        // Act
        HttpResponseMessage noIdentifiers = await alice.PostAsJsonAsync("/api/bank-contacts", Body("No one", "Debt", false));
        HttpResponseMessage shortCard = await alice.PostAsJsonAsync("/api/bank-contacts", Body("Short", "Debt", false, ("Card", "12")));
        HttpResponseMessage badKind = await alice.PostAsJsonAsync("/api/bank-contacts", Body("Kind", "Loan", false, ("Card", "1111")));
        HttpResponseMessage taken = await alice.PostAsJsonAsync("/api/bank-contacts", Body("Copy", "Debt", false, ("Card", "4321")));

        // Assert
        noIdentifiers.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        shortCard.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        badKind.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        taken.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await taken.Content.ReadAsStringAsync()).Should().Contain("BankContact.IdentifierTaken");
        (await alice.GetFromJsonAsync<List<BankContactResponse>>("/api/bank-contacts"))!.Should().HaveCount(1);

        // Act
        HttpResponseMessage bobUpdate = await bob.PutAsJsonAsync($"/api/bank-contacts/{id}", Body("Hacked", "Gift", false, ("Card", "4321")));
        HttpResponseMessage bobDelete = await bob.DeleteAsync($"/api/bank-contacts/{id}");

        // Assert
        bobUpdate.StatusCode.Should().Be(HttpStatusCode.NotFound);
        bobDelete.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await bob.GetFromJsonAsync<List<BankContactResponse>>("/api/bank-contacts"))!.Should().BeEmpty();
        (await alice.GetFromJsonAsync<List<BankContactResponse>>("/api/bank-contacts"))!.Single().Name.Should().Be("Ivan Petrenko");

        // Act
        HttpResponseMessage update = await alice.PutAsJsonAsync($"/api/bank-contacts/{id}", Body("Ivan P.", "Gift", false, ("Card", "4321")));

        // Assert
        update.StatusCode.Should().Be(HttpStatusCode.NoContent);
        BankContactResponse changed = (await alice.GetFromJsonAsync<List<BankContactResponse>>("/api/bank-contacts"))!.Single();
        changed.Name.Should().Be("Ivan P.");
        changed.Kind.Should().Be("Gift");
        changed.Identifiers.Should().ContainSingle();

        // Act
        HttpResponseMessage second = await alice.PostAsJsonAsync("/api/bank-contacts", Body("Me", "Ask", true, ("Card", "1111")));
        HttpResponseMessage again = await alice.PostAsJsonAsync("/api/bank-contacts", Body("Me again", "Ask", true, ("Card", "2222")));

        // Assert
        second.StatusCode.Should().Be(HttpStatusCode.OK);
        again.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await again.Content.ReadAsStringAsync()).Should().Contain("BankContact.OwnAlreadyExists");

        // Act
        HttpResponseMessage delete = await alice.DeleteAsync($"/api/bank-contacts/{id}");

        // Assert
        delete.StatusCode.Should().Be(HttpStatusCode.NoContent);
        using IServiceScope scope = CreateDbScope();
        (await scope.ServiceProvider.GetRequiredService<DeedDbContext>().BankContactIdentifiers.CountAsync(i => i.ContactId == id)).Should().Be(0);
    }

    private static object Body(
        string name,
        string kind,
        bool isOwn,
        params (string Type, string Value)[] identifiers)
        => new
        {
            name,
            kind,
            isOwn,
            identifiers = identifiers.Select(i => new { type = i.Type, value = i.Value }).ToArray()
        };

    private static async Task<int> CreateContactAsync(
        HttpClient client,
        string name,
        string kind,
        bool isOwn,
        params (string Type, string Value)[] identifiers)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/bank-contacts", Body(name, kind, isOwn, identifiers));
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<int>();
    }

    private static string NewKey() => $"{Guid.NewGuid():N}{Guid.NewGuid():N}";

    private static string NewId() => Guid.NewGuid().ToString("N")[..12];

    private static string Event(
        string account,
        string id,
        long amount,
        string description,
        int mcc = 5411,
        int secondsOffset = 0)
        => JsonSerializer.Serialize(new
        {
            type = "StatementItem",
            data = new
            {
                account,
                statementItem = new
                {
                    id,
                    time = DateTimeOffset.UtcNow.AddSeconds(secondsOffset).ToUnixTimeSeconds(),
                    description,
                    mcc,
                    amount,
                    currencyCode = 980
                }
            }
        });

    private Task<HttpResponseMessage> PostAsync(
        string key,
        string json)
        => Client.PostAsync($"{Webhook}?key={key}", new StringContent(json, Encoding.UTF8, "application/json"));

    private async Task<(int CapitalId, string Account)> SeedConnectionAsync(
        HttpClient user,
        string userId,
        string key,
        decimal balance)
    {
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", balance, $"Card {Guid.NewGuid():N}"[..14]);
        string account = $"acc{Guid.NewGuid():N}"[..20];

        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        db.BankConnections.Add(new BankConnection
        {
            Provider = BankProvider.Monobank,
            EncryptedToken = "not-a-real-token",
            AccountIban = $"UA{Guid.NewGuid():N}"[..29],
            ProviderAccountId = account,
            WebhookKey = key,
            Label = "Mono",
            Currency = "UAH",
            CapitalId = capitalId,
            AutoImport = true,
            Status = BankConnectionStatus.Active,
            LastSyncAt = DateTimeOffset.UtcNow,
            CreatedBy = userId
        });
        await db.SaveChangesAsync();

        return (capitalId, account);
    }
}
