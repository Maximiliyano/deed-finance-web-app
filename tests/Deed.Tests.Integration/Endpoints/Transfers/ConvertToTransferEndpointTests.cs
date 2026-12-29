using System.Net;
using System.Net.Http.Json;
using Deed.Application.UserSettings.Responses;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Infrastructure.Persistence;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Deed.Tests.Integration.Endpoints.Transfers;

public sealed class ConvertToTransferEndpointTests(DeedApiFactory factory)
    : IntegrationTest(factory, "api/transfers")
{
    [Fact]
    public async Task ConvertExpense_Recalculating_OnlyTheOtherCapitalMovesAndTheExpenseBecomesATransfer()
    {
        // Arrange
        string userId = NewUserId("conv");
        HttpClient user = ClientFor(userId);
        int wallet = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m);
        int savings = await ApiHelpers.CreateCapitalAsync(user, "UAH", 500m);
        int expenseId = await CreateExpenseAsync(user, wallet, 200m);
        (await ApiHelpers.GetCapitalAsync(user, wallet)).Balance.Should().Be(800m);

        // Act
        HttpResponseMessage response = await user.PostAsJsonAsync($"/api/expenses/{expenseId}/as-transfer", new { capitalId = savings, keepBalances = false });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.GetCapitalAsync(user, wallet)).Balance.Should().Be(800m);
        (await ApiHelpers.GetCapitalAsync(user, savings)).Balance.Should().Be(700m);
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            Transfer transfer = await db.Transfers.SingleAsync(t => t.CreatedBy == userId);
            transfer.SourceCapitalId.Should().Be(wallet);
            transfer.DestinationCapitalId.Should().Be(savings);
            transfer.Amount.Should().Be(200m);
            transfer.DestinationAmount.Should().Be(200m);
            (await db.Expenses.IgnoreQueryFilters().SingleAsync(e => e.Id == expenseId)).IsDeleted.Should().BeTrue();
        }

        // Act
        HttpResponseMessage again = await user.PostAsJsonAsync($"/api/expenses/{expenseId}/as-transfer", new { capitalId = savings, keepBalances = false });

        // Assert
        again.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ApiHelpers.GetCapitalAsync(user, wallet)).Balance.Should().Be(800m);
        (await ApiHelpers.GetCapitalAsync(user, savings)).Balance.Should().Be(700m);
        using IServiceScope check = CreateDbScope();
        (await check.ServiceProvider.GetRequiredService<DeedDbContext>().Transfers.CountAsync(t => t.CreatedBy == userId)).Should().Be(1);
    }

    [Fact]
    public async Task ConvertExpense_KeepingBalances_ChangesNoBalanceAtAll()
    {
        // Arrange
        string userId = NewUserId("conv");
        HttpClient user = ClientFor(userId);
        int wallet = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m);
        int savings = await ApiHelpers.CreateCapitalAsync(user, "UAH", 500m);
        int expenseId = await CreateExpenseAsync(user, wallet, 200m);

        // Act
        HttpResponseMessage response = await user.PostAsJsonAsync($"/api/expenses/{expenseId}/as-transfer", new { capitalId = savings, keepBalances = true });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.GetCapitalAsync(user, wallet)).Balance.Should().Be(800m);
        (await ApiHelpers.GetCapitalAsync(user, savings)).Balance.Should().Be(500m);
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        (await db.Transfers.SingleAsync(t => t.CreatedBy == userId)).Amount.Should().Be(200m);
        (await db.Expenses.IgnoreQueryFilters().SingleAsync(e => e.Id == expenseId)).IsDeleted.Should().BeTrue();
    }

    [Fact]
    public async Task ConvertIncome_Recalculating_TheOtherCapitalIsTheSource()
    {
        // Arrange
        string userId = NewUserId("conv");
        HttpClient user = ClientFor(userId);
        int wallet = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m);
        int savings = await ApiHelpers.CreateCapitalAsync(user, "UAH", 500m);
        int incomeId = await CreateIncomeAsync(user, wallet, 300m);
        (await ApiHelpers.GetCapitalAsync(user, wallet)).Balance.Should().Be(1300m);

        // Act
        HttpResponseMessage response = await user.PostAsJsonAsync($"/api/incomes/{incomeId}/as-transfer", new { capitalId = savings, keepBalances = false });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.GetCapitalAsync(user, wallet)).Balance.Should().Be(1300m);
        (await ApiHelpers.GetCapitalAsync(user, savings)).Balance.Should().Be(200m);
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        Transfer transfer = await db.Transfers.SingleAsync(t => t.CreatedBy == userId);
        transfer.SourceCapitalId.Should().Be(savings);
        transfer.DestinationCapitalId.Should().Be(wallet);
        transfer.Amount.Should().Be(300m);
        (await db.Incomes.IgnoreQueryFilters().SingleAsync(i => i.Id == incomeId)).IsDeleted.Should().BeTrue();
    }

    [Fact]
    public async Task ConvertIncome_KeepingBalances_ChangesNoBalanceAtAll()
    {
        // Arrange
        string userId = NewUserId("conv");
        HttpClient user = ClientFor(userId);
        int wallet = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m);
        int savings = await ApiHelpers.CreateCapitalAsync(user, "UAH", 500m);
        int incomeId = await CreateIncomeAsync(user, wallet, 300m);

        // Act
        HttpResponseMessage response = await user.PostAsJsonAsync($"/api/incomes/{incomeId}/as-transfer", new { capitalId = savings, keepBalances = true });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.GetCapitalAsync(user, wallet)).Balance.Should().Be(1300m);
        (await ApiHelpers.GetCapitalAsync(user, savings)).Balance.Should().Be(500m);
    }

    [Fact]
    public async Task ConvertExpense_OtherCurrencyNeedsTheOtherAmount_AndARejectedCallChangesNothing()
    {
        // Arrange
        string userId = NewUserId("conv");
        HttpClient user = ClientFor(userId);
        int wallet = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m);
        int dollars = await ApiHelpers.CreateCapitalAsync(user, "USD", 10m);
        int expenseId = await CreateExpenseAsync(user, wallet, 400m);

        // Act
        HttpResponseMessage missing = await user.PostAsJsonAsync($"/api/expenses/{expenseId}/as-transfer", new { capitalId = dollars });

        // Assert
        missing.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ApiHelpers.GetCapitalAsync(user, wallet)).Balance.Should().Be(600m);
        (await ApiHelpers.GetCapitalAsync(user, dollars)).Balance.Should().Be(10m);
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            (await db.Transfers.CountAsync(t => t.CreatedBy == userId)).Should().Be(0);
            (await db.Expenses.SingleAsync(e => e.Id == expenseId)).IsDeleted.Should().BeFalse();
        }

        // Act
        HttpResponseMessage typed = await user.PostAsJsonAsync($"/api/expenses/{expenseId}/as-transfer", new { capitalId = dollars, otherAmount = 10m });

        // Assert
        typed.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.GetCapitalAsync(user, wallet)).Balance.Should().Be(600m);
        (await ApiHelpers.GetCapitalAsync(user, dollars)).Balance.Should().Be(20m);
        using IServiceScope check = CreateDbScope();
        Transfer transfer = await check.ServiceProvider.GetRequiredService<DeedDbContext>().Transfers.SingleAsync(t => t.CreatedBy == userId);
        transfer.Amount.Should().Be(400m);
        transfer.DestinationAmount.Should().Be(10m);
    }

    [Fact]
    public async Task ConvertExpense_ToAManagedCapital_NeedsKeepBalancesBecauseTheBankOwnsThatBalance()
    {
        // Arrange
        string userId = NewUserId("conv");
        HttpClient user = ClientFor(userId);
        int wallet = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m);
        int bank = await ApiHelpers.CreateCapitalAsync(user, "UAH", 5000m);
        await MarkManagedAsync(bank);
        int expenseId = await CreateExpenseAsync(user, wallet, 100m);

        // Act
        HttpResponseMessage recalculating = await user.PostAsJsonAsync($"/api/expenses/{expenseId}/as-transfer", new { capitalId = bank, keepBalances = false });

        // Assert
        recalculating.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ApiHelpers.GetCapitalAsync(user, wallet)).Balance.Should().Be(900m);
        (await ApiHelpers.GetCapitalAsync(user, bank)).Balance.Should().Be(5000m);
        using (IServiceScope scope = CreateDbScope())
        {
            (await scope.ServiceProvider.GetRequiredService<DeedDbContext>().Transfers.CountAsync(t => t.CreatedBy == userId)).Should().Be(0);
        }

        // Act
        HttpResponseMessage keeping = await user.PostAsJsonAsync($"/api/expenses/{expenseId}/as-transfer", new { capitalId = bank, keepBalances = true });

        // Assert
        keeping.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.GetCapitalAsync(user, wallet)).Balance.Should().Be(900m);
        (await ApiHelpers.GetCapitalAsync(user, bank)).Balance.Should().Be(5000m);
    }

    [Fact]
    public async Task Convert_SameCapitalOrSomeoneElsesRecords_IsRejectedAndChangesNothing()
    {
        // Arrange
        string ownerId = NewUserId("conv");
        HttpClient owner = ClientFor(ownerId);
        HttpClient stranger = ClientFor(NewUserId("stranger"));
        int wallet = await ApiHelpers.CreateCapitalAsync(owner, "UAH", 1000m);
        int strangerWallet = await ApiHelpers.CreateCapitalAsync(stranger, "UAH", 1000m);
        int expenseId = await CreateExpenseAsync(owner, wallet, 100m);

        // Act
        HttpResponseMessage sameCapital = await owner.PostAsJsonAsync($"/api/expenses/{expenseId}/as-transfer", new { capitalId = wallet });
        HttpResponseMessage strangersCapital = await owner.PostAsJsonAsync($"/api/expenses/{expenseId}/as-transfer", new { capitalId = strangerWallet });
        HttpResponseMessage strangersExpense = await stranger.PostAsJsonAsync($"/api/expenses/{expenseId}/as-transfer", new { capitalId = strangerWallet });

        // Assert
        sameCapital.IsSuccessStatusCode.Should().BeFalse();
        strangersCapital.StatusCode.Should().Be(HttpStatusCode.NotFound);
        strangersExpense.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ApiHelpers.GetCapitalAsync(owner, wallet)).Balance.Should().Be(900m);
        (await ApiHelpers.GetCapitalAsync(stranger, strangerWallet)).Balance.Should().Be(1000m);
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        (await db.Transfers.CountAsync(t => t.CreatedBy == ownerId)).Should().Be(0);
        (await db.Expenses.SingleAsync(e => e.Id == expenseId)).IsDeleted.Should().BeFalse();
    }

    [Fact]
    public async Task KeepBalanceOnConvert_IsSavedWithTheSettingsForNextTime()
    {
        // Arrange
        HttpClient user = ClientFor(NewUserId("conv"));

        // Act
        HttpResponseMessage saved = await user.PutAsJsonAsync("/api/user-settings", new
        {
            currency = "UAH",
            balanceReminderEnabled = false,
            balanceReminderCron = (string?)null,
            expenseReminderEnabled = false,
            expenseReminderCron = (string?)null,
            debtReminderEnabled = false,
            debtReminderCron = (string?)null,
            emailNotificationsEnabled = false,
            keepBalanceOnConvert = true
        });

        // Assert
        saved.IsSuccessStatusCode.Should().BeTrue();
        UserSettingsResponse? settings = await user.GetFromJsonAsync<UserSettingsResponse>("/api/user-settings");
        settings!.KeepBalanceOnConvert.Should().BeTrue();

        // Act
        await ApiHelpers.SaveSettingsAsync(user);

        // Assert
        (await user.GetFromJsonAsync<UserSettingsResponse>("/api/user-settings"))!.KeepBalanceOnConvert.Should().BeFalse();
    }

    private async Task<int> CreateExpenseAsync(
        HttpClient user,
        int capitalId,
        decimal amount)
    {
        HttpResponseMessage response = await user.PostAsJsonAsync("/api/expenses", new
        {
            capitalId,
            categoryId = await CategoryIdAsync(CategoryType.Expenses),
            amount,
            paymentDate = "2026-01-01T00:00:00+00:00",
            purpose = "Convert me",
            tagNames = Array.Empty<string>()
        });
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<int>();
    }

    private async Task<int> CreateIncomeAsync(
        HttpClient user,
        int capitalId,
        decimal amount)
    {
        HttpResponseMessage response = await user.PostAsJsonAsync("/api/incomes", new
        {
            capitalId,
            categoryId = await CategoryIdAsync(CategoryType.Incomes),
            amount,
            paymentDate = "2026-01-01T00:00:00+00:00",
            purpose = "Convert me"
        });
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<int>();
    }

    private async Task<int> CategoryIdAsync(CategoryType type)
    {
        using IServiceScope scope = CreateDbScope();

        return await scope.ServiceProvider.GetRequiredService<DeedDbContext>().Categories
            .Where(c => c.Type == type)
            .Select(c => c.Id)
            .FirstAsync();
    }

    private async Task MarkManagedAsync(int capitalId)
    {
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        Capital capital = await db.Capitals.SingleAsync(c => c.Id == capitalId);
        capital.IsManaged = true;
        await db.SaveChangesAsync();
    }
}
