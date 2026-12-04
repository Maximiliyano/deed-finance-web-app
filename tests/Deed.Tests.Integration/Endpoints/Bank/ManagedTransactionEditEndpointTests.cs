using System.Net;
using System.Net.Http.Json;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Infrastructure.Persistence;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Deed.Tests.Integration.Endpoints.Bank;

public sealed class ManagedTransactionEditEndpointTests(DeedApiFactory factory)
    : IntegrationTest(factory, "api/expenses")
{
    [Fact]
    public async Task Expense_OnAManagedCapital_CapitalAndAmountAreLockedWhileNoteAndCategoryStayEditable()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int manual = await ApiHelpers.CreateCapitalAsync(user, "UAH", 500m);
        int managed = await CreateManagedCapitalAsync(user, 850m);
        (int first, int second) = await TwoCategoriesAsync(CategoryType.Expenses);
        DateTimeOffset bankTime = DateTimeOffset.UtcNow.AddHours(-5);
        int expenseId = await SeedExpenseAsync(userId, managed, 150m, first, bankTime);

        // Act
        HttpResponseMessage toAnotherCapital = await user.PutAsJsonAsync("/api/expenses", new { id = expenseId, capitalId = manual, purpose = "Moved" });

        // Assert
        toAnotherCapital.IsSuccessStatusCode.Should().BeFalse();
        (await toAnotherCapital.Content.ReadAsStringAsync()).Should().Contain("Capital.Managed");
        (await ApiHelpers.GetCapitalAsync(user, managed)).Balance.Should().Be(850m);
        (await ApiHelpers.GetCapitalAsync(user, manual)).Balance.Should().Be(500m);

        // Act
        HttpResponseMessage newAmount = await user.PutAsJsonAsync("/api/expenses", new { id = expenseId, amount = 999m });

        // Assert
        newAmount.IsSuccessStatusCode.Should().BeFalse();
        (await newAmount.Content.ReadAsStringAsync()).Should().Contain("Capital.Managed");
        (await ApiHelpers.GetCapitalAsync(user, managed)).Balance.Should().Be(850m);
        Expense untouched = await LoadExpenseAsync(expenseId);
        untouched.CapitalId.Should().Be(managed);
        untouched.Amount.Should().Be(150m);
        untouched.Purpose.Should().BeNull();

        // Act
        HttpResponseMessage details = await user.PutAsJsonAsync("/api/expenses", new
        {
            id = expenseId,
            categoryId = second,
            purpose = "Groceries",
            date = bankTime.AddDays(-2)
        });

        // Assert
        details.StatusCode.Should().Be(HttpStatusCode.NoContent);
        Expense edited = await LoadExpenseAsync(expenseId);
        edited.CategoryId.Should().Be(second);
        edited.Purpose.Should().Be("Groceries");
        edited.CapitalId.Should().Be(managed);
        edited.Amount.Should().Be(150m);
        edited.PaymentDate.Should().BeCloseTo(bankTime, TimeSpan.FromSeconds(1));
        (await ApiHelpers.GetCapitalAsync(user, managed)).Balance.Should().Be(850m);
        (await ApiHelpers.GetCapitalAsync(user, manual)).Balance.Should().Be(500m);

        // Act
        HttpResponseMessage sameAmountAndCapital = await user.PutAsJsonAsync("/api/expenses", new
        {
            id = expenseId,
            capitalId = managed,
            amount = 150m,
            purpose = "Groceries",
            categoryId = second
        });

        // Assert
        sameAmountAndCapital.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await ApiHelpers.GetCapitalAsync(user, managed)).Balance.Should().Be(850m);
    }

    [Fact]
    public async Task Expense_OfAnotherUser_CannotBeEditedAndStaysAsItWas()
    {
        // Arrange
        string aliceId = NewUserId("alice");
        HttpClient alice = ClientFor(aliceId);
        HttpClient bob = ClientFor(NewUserId("bob"));
        int managed = await CreateManagedCapitalAsync(alice, 850m);
        (int first, int second) = await TwoCategoriesAsync(CategoryType.Expenses);
        int expenseId = await SeedExpenseAsync(aliceId, managed, 150m, first, DateTimeOffset.UtcNow.AddHours(-5));

        // Act
        HttpResponseMessage response = await bob.PutAsJsonAsync("/api/expenses", new { id = expenseId, categoryId = second, purpose = "Hacked" });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        Expense untouched = await LoadExpenseAsync(expenseId);
        untouched.CategoryId.Should().Be(first);
        untouched.Purpose.Should().BeNull();
        (await ApiHelpers.GetCapitalAsync(alice, managed)).Balance.Should().Be(850m);
    }

    [Fact]
    public async Task Expense_FromAManualCapital_CannotBeMovedIntoAManagedOne()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int manual = await ApiHelpers.CreateCapitalAsync(user, "UAH", 400m);
        int managed = await CreateManagedCapitalAsync(user, 850m);
        (int category, _) = await TwoCategoriesAsync(CategoryType.Expenses);
        int expenseId = await SeedManualExpenseAsync(userId, manual, 100m, category);

        // Act
        HttpResponseMessage response = await user.PutAsJsonAsync("/api/expenses", new { id = expenseId, capitalId = managed });

        // Assert
        response.IsSuccessStatusCode.Should().BeFalse();
        (await response.Content.ReadAsStringAsync()).Should().Contain("Capital.Managed");
        (await LoadExpenseAsync(expenseId)).CapitalId.Should().Be(manual);
        (await ApiHelpers.GetCapitalAsync(user, manual)).Balance.Should().Be(400m);
        (await ApiHelpers.GetCapitalAsync(user, managed)).Balance.Should().Be(850m);
    }

    [Fact]
    public async Task Expense_ThatCameFromTheBank_CannotChangeCapitalEvenWhenTheCapitalIsNoLongerManaged()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int source = await ApiHelpers.CreateCapitalAsync(user, "UAH", 600m);
        int other = await ApiHelpers.CreateCapitalAsync(user, "UAH", 300m);
        (int first, int second) = await TwoCategoriesAsync(CategoryType.Expenses);
        int expenseId = await SeedExpenseAsync(userId, source, 100m, first, DateTimeOffset.UtcNow.AddHours(-4));

        // Act
        HttpResponseMessage moved = await user.PutAsJsonAsync("/api/expenses", new { id = expenseId, capitalId = other });

        // Assert
        moved.IsSuccessStatusCode.Should().BeFalse();
        (await moved.Content.ReadAsStringAsync()).Should().Contain("Capital.BankRowLocked");
        (await LoadExpenseAsync(expenseId)).CapitalId.Should().Be(source);
        (await ApiHelpers.GetCapitalAsync(user, source)).Balance.Should().Be(600m);
        (await ApiHelpers.GetCapitalAsync(user, other)).Balance.Should().Be(300m);

        // Act
        HttpResponseMessage recategorised = await user.PutAsJsonAsync("/api/expenses", new { id = expenseId, categoryId = second, purpose = "Fixed" });

        // Assert
        recategorised.StatusCode.Should().Be(HttpStatusCode.NoContent);
        Expense edited = await LoadExpenseAsync(expenseId);
        edited.CategoryId.Should().Be(second);
        edited.CapitalId.Should().Be(source);
        (await ApiHelpers.GetCapitalAsync(user, source)).Balance.Should().Be(600m);
    }

    [Fact]
    public async Task Income_OnAManagedCapital_AmountIsLockedWhileNoteCategoryAndTheBankTimeAreKept()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int managed = await CreateManagedCapitalAsync(user, 1200m);
        (int first, int second) = await TwoCategoriesAsync(CategoryType.Incomes);
        DateTimeOffset bankTime = DateTimeOffset.UtcNow.AddHours(-6);
        int incomeId = await SeedIncomeAsync(userId, managed, 200m, first, bankTime);

        // Act
        HttpResponseMessage newAmount = await user.PutAsJsonAsync("/api/incomes", new { id = incomeId, amount = 300m });

        // Assert
        newAmount.IsSuccessStatusCode.Should().BeFalse();
        (await newAmount.Content.ReadAsStringAsync()).Should().Contain("Capital.Managed");
        (await ApiHelpers.GetCapitalAsync(user, managed)).Balance.Should().Be(1200m);
        (await LoadIncomeAsync(incomeId)).Amount.Should().Be(200m);

        // Act
        HttpResponseMessage details = await user.PutAsJsonAsync("/api/incomes", new
        {
            id = incomeId,
            categoryId = second,
            purpose = "Salary",
            paymentDate = bankTime.AddDays(-3)
        });

        // Assert
        details.StatusCode.Should().Be(HttpStatusCode.OK);
        Income edited = await LoadIncomeAsync(incomeId);
        edited.CategoryId.Should().Be(second);
        edited.Purpose.Should().Be("Salary");
        edited.Amount.Should().Be(200m);
        edited.CapitalId.Should().Be(managed);
        edited.PaymentDate.Should().BeCloseTo(bankTime, TimeSpan.FromSeconds(1));
        (await ApiHelpers.GetCapitalAsync(user, managed)).Balance.Should().Be(1200m);
    }

    private async Task<int> CreateManagedCapitalAsync(
        HttpClient user,
        decimal balance)
    {
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", balance, $"Bank {Guid.NewGuid():N}"[..14]);

        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        (await db.Capitals.SingleAsync(c => c.Id == capitalId)).IsManaged = true;
        await db.SaveChangesAsync();

        return capitalId;
    }

    private async Task<(int First, int Second)> TwoCategoriesAsync(CategoryType type)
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

    private Task<int> SeedExpenseAsync(
        string userId,
        int capitalId,
        decimal amount,
        int categoryId,
        DateTimeOffset paymentDate)
        => SaveExpenseAsync(userId, capitalId, amount, categoryId, paymentDate, $"mono:{Guid.NewGuid():N}"[..20]);

    private Task<int> SeedManualExpenseAsync(
        string userId,
        int capitalId,
        decimal amount,
        int categoryId)
        => SaveExpenseAsync(userId, capitalId, amount, categoryId, DateTimeOffset.UtcNow.AddHours(-2), null);

    private async Task<int> SaveExpenseAsync(
        string userId,
        int capitalId,
        decimal amount,
        int categoryId,
        DateTimeOffset paymentDate,
        string? externalId)
    {
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        Expense expense = new() { Amount = amount, PaymentDate = paymentDate, CategoryId = categoryId, CapitalId = capitalId, BankExternalId = externalId, CreatedBy = userId };
        db.Expenses.Add(expense);
        await db.SaveChangesAsync();

        return expense.Id;
    }

    private async Task<int> SeedIncomeAsync(
        string userId,
        int capitalId,
        decimal amount,
        int categoryId,
        DateTimeOffset paymentDate)
    {
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        Income income = new() { Amount = amount, PaymentDate = paymentDate, CategoryId = categoryId, CapitalId = capitalId, BankExternalId = $"mono:{Guid.NewGuid():N}"[..20], CreatedBy = userId };
        db.Incomes.Add(income);
        await db.SaveChangesAsync();

        return income.Id;
    }

    private async Task<Expense> LoadExpenseAsync(int id)
    {
        using IServiceScope scope = CreateDbScope();

        return await scope.ServiceProvider.GetRequiredService<DeedDbContext>().Expenses.AsNoTracking().SingleAsync(e => e.Id == id);
    }

    private async Task<Income> LoadIncomeAsync(int id)
    {
        using IServiceScope scope = CreateDbScope();

        return await scope.ServiceProvider.GetRequiredService<DeedDbContext>().Incomes.AsNoTracking().SingleAsync(i => i.Id == id);
    }
}
