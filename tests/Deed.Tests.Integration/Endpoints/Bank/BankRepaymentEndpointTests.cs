using System.Net;
using System.Net.Http.Json;
using Deed.Application.Debts.Responses;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Infrastructure.Persistence;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Deed.Tests.Integration.Endpoints.Bank;

public sealed class BankRepaymentEndpointTests(DeedApiFactory factory)
    : IntegrationTest(factory, "api/bank-notifications")
{
    [Fact]
    public async Task AsRepayment_PartialThenTheRest_ReducesTheDebtAndClosesItOnlyAtZero()
    {
        // Arrange
        string userId = NewUserId("lender");
        HttpClient user = ClientFor(userId);
        int wallet = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m);
        (int connectionId, int bankCapital) = await SeedManagedConnectionAsync(userId, 5000m);
        int debtId = await CreateLentDebtAsync(user, wallet, 300m);
        (await ApiHelpers.GetCapitalAsync(user, wallet)).Balance.Should().Be(700m);
        int first = await SeedIncomingAsync(userId, connectionId, 100m, BankImportStatus.Pending);

        // Act
        HttpResponseMessage partial = await user.PostAsJsonAsync($"/api/bank-notifications/{first}/as-repayment", new { debtId });

        // Assert
        partial.StatusCode.Should().Be(HttpStatusCode.NoContent);
        DebtResponse afterFirst = await GetDebtAsync(user, debtId);
        afterFirst.RepaidAmount.Should().Be(100m);
        afterFirst.IsPaid.Should().BeFalse();
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(5100m);
        (await ApiHelpers.GetCapitalAsync(user, wallet)).Balance.Should().Be(700m);
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            BankNotification notification = await db.BankNotifications.SingleAsync(n => n.Id == first);
            notification.ImportStatus.Should().Be(BankImportStatus.Imported);
            (await db.Incomes.CountAsync(i => i.CreatedBy == userId)).Should().Be(0);
            (await db.Debts.SingleAsync(d => d.Id == debtId)).RepaidByExternalId.Should().Be(notification.ExternalId);
        }

        // Act
        HttpResponseMessage again = await user.PostAsJsonAsync($"/api/bank-notifications/{first}/as-repayment", new { debtId });

        // Assert
        again.IsSuccessStatusCode.Should().BeFalse();
        (await GetDebtAsync(user, debtId)).RepaidAmount.Should().Be(100m);
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(5100m);

        // Arrange
        int tooMuch = await SeedIncomingAsync(userId, connectionId, 250m, BankImportStatus.Pending);

        // Act
        HttpResponseMessage rejected = await user.PostAsJsonAsync($"/api/bank-notifications/{tooMuch}/as-repayment", new { debtId });

        // Assert
        rejected.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await GetDebtAsync(user, debtId)).RepaidAmount.Should().Be(100m);
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(5100m);
        using (IServiceScope scope = CreateDbScope())
        {
            (await scope.ServiceProvider.GetRequiredService<DeedDbContext>().BankNotifications.SingleAsync(n => n.Id == tooMuch)).ImportStatus.Should().Be(BankImportStatus.Pending);
        }

        // Arrange
        int rest = await SeedIncomingAsync(userId, connectionId, 200m, BankImportStatus.Pending);

        // Act
        HttpResponseMessage closing = await user.PostAsJsonAsync($"/api/bank-notifications/{rest}/as-repayment", new { debtId });

        // Assert
        closing.StatusCode.Should().Be(HttpStatusCode.NoContent);
        DebtResponse done = await GetDebtAsync(user, debtId);
        done.RepaidAmount.Should().Be(300m);
        done.IsPaid.Should().BeTrue();
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(5300m);
    }

    [Fact]
    public async Task AsRepayment_AnAlreadyImportedIncome_IsReplacedWithoutChangingTheBankBalance()
    {
        // Arrange
        string userId = NewUserId("lender");
        HttpClient user = ClientFor(userId);
        int wallet = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m);
        (int connectionId, int bankCapital) = await SeedManagedConnectionAsync(userId, 5100m);
        int debtId = await CreateLentDebtAsync(user, wallet, 100m);
        int notificationId = await SeedIncomingAsync(userId, connectionId, 100m, BankImportStatus.Imported);
        string externalId = await ExternalIdAsync(notificationId);
        await SeedIncomeAsync(userId, bankCapital, externalId, 100m);

        // Act
        HttpResponseMessage response = await user.PostAsJsonAsync($"/api/bank-notifications/{notificationId}/as-repayment", new { debtId });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await GetDebtAsync(user, debtId)).IsPaid.Should().BeTrue();
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(5100m);
        using IServiceScope scope = CreateDbScope();
        (await scope.ServiceProvider.GetRequiredService<DeedDbContext>().Incomes.CountAsync(i => i.CreatedBy == userId)).Should().Be(0);
    }

    [Fact]
    public async Task AsRepayment_WrongDirectionOrSomeoneElsesDebt_IsRejectedAndChangesNothing()
    {
        // Arrange
        string userId = NewUserId("lender");
        HttpClient user = ClientFor(userId);
        HttpClient stranger = ClientFor(NewUserId("stranger"));
        int wallet = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m);
        int strangerWallet = await ApiHelpers.CreateCapitalAsync(stranger, "UAH", 1000m);
        (int connectionId, int bankCapital) = await SeedManagedConnectionAsync(userId, 5000m);
        int lent = await CreateLentDebtAsync(user, wallet, 300m);
        int strangersDebt = await CreateLentDebtAsync(stranger, strangerWallet, 300m);
        int outgoing = await SeedNotificationAsync(userId, connectionId, BankTransactionDirection.Outgoing, 100m, BankImportStatus.Pending);
        int incoming = await SeedIncomingAsync(userId, connectionId, 100m, BankImportStatus.Pending);

        // Act
        HttpResponseMessage wrongDirection = await user.PostAsJsonAsync($"/api/bank-notifications/{outgoing}/as-repayment", new { debtId = lent });
        HttpResponseMessage notYours = await user.PostAsJsonAsync($"/api/bank-notifications/{incoming}/as-repayment", new { debtId = strangersDebt });

        // Assert
        wrongDirection.StatusCode.Should().Be(HttpStatusCode.Conflict);
        notYours.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await GetDebtAsync(user, lent)).RepaidAmount.Should().Be(0m);
        (await GetDebtAsync(stranger, strangersDebt)).RepaidAmount.Should().Be(0m);
        (await ApiHelpers.GetCapitalAsync(user, bankCapital)).Balance.Should().Be(5000m);
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        (await db.BankNotifications.SingleAsync(n => n.Id == incoming)).ImportStatus.Should().Be(BankImportStatus.Pending);
        (await db.BankNotifications.SingleAsync(n => n.Id == outgoing)).ImportStatus.Should().Be(BankImportStatus.Pending);
    }

    private static async Task<int> CreateLentDebtAsync(
        HttpClient user,
        int capitalId,
        decimal amount)
    {
        HttpResponseMessage response = await user.PostAsJsonAsync("/api/debts", new
        {
            item = "Darynka",
            amount,
            currency = "UAH",
            source = "Me",
            recipient = "Darynka",
            borrowedAt = "2026-01-01T00:00:00+00:00",
            deadlineAt = (string?)null,
            note = (string?)null,
            capitalId,
            direction = "Lent"
        });
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<int>();
    }

    private static async Task<DebtResponse> GetDebtAsync(
        HttpClient user,
        int id)
        => (await user.GetFromJsonAsync<List<DebtResponse>>("/api/debts"))!.Single(d => d.Id == id);

    private Task<int> SeedIncomingAsync(
        string userId,
        int connectionId,
        decimal amount,
        BankImportStatus status)
        => SeedNotificationAsync(userId, connectionId, BankTransactionDirection.Incoming, amount, status);

    private async Task<string> ExternalIdAsync(int notificationId)
    {
        using IServiceScope scope = CreateDbScope();

        return await scope.ServiceProvider.GetRequiredService<DeedDbContext>().BankNotifications
            .Where(n => n.Id == notificationId)
            .Select(n => n.ExternalId)
            .SingleAsync();
    }

    private async Task<(int ConnectionId, int CapitalId)> SeedManagedConnectionAsync(
        string userId,
        decimal balance)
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
            ProviderAccountId = "account",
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

    private async Task<int> SeedNotificationAsync(
        string userId,
        int connectionId,
        BankTransactionDirection direction,
        decimal amount,
        BankImportStatus status)
    {
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        BankNotification notification = new()
        {
            Kind = BankNotificationKind.Transaction,
            Direction = direction,
            Type = BankTransactionType.TopUp,
            ExternalId = $"mono:{Guid.NewGuid():N}"[..20],
            Amount = amount,
            Currency = "UAH",
            Counterparty = "Darynka",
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
}
