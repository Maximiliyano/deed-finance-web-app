using System.Net;
using System.Net.Http.Json;
using Deed.Application.Debts.Responses;
using Deed.Domain.Entities;
using Deed.Infrastructure.Persistence;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Deed.Tests.Integration.Endpoints.Debts;

public sealed class DebtDirectionEndpointTests(DeedApiFactory factory) : IntegrationTest(factory, "api/debts")
{
    [Fact]
    public async Task LentDebt_TakesTheMoneyOutOfTheCapitalAndPayingItBackPutsItBack()
    {
        // Arrange
        HttpClient user = ClientFor(NewUserId("lender"));
        int wallet = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m);

        // Act
        int id = await CreateAsync(user, "Lent", wallet, 300m);

        // Assert
        (await ApiHelpers.GetCapitalAsync(user, wallet)).Balance.Should().Be(700m);
        DebtResponse debt = (await user.GetFromJsonAsync<List<DebtResponse>>("/api/debts"))!.Should().ContainSingle().Subject;
        debt.Id.Should().Be(id);
        debt.Direction.Should().Be("Lent");
        debt.IsBankLinked.Should().BeFalse();

        // Act
        HttpResponseMessage paid = await user.PutAsJsonAsync($"/api/debts/{id}", UpdateBody(debt, wallet));

        // Assert
        paid.IsSuccessStatusCode.Should().BeTrue();
        (await ApiHelpers.GetCapitalAsync(user, wallet)).Balance.Should().Be(1000m);
        (await user.GetFromJsonAsync<List<DebtResponse>>("/api/debts"))!.Single().IsPaid.Should().BeTrue();

        // Act
        HttpResponseMessage again = await user.PutAsJsonAsync($"/api/debts/{id}", UpdateBody(debt, wallet));

        // Assert
        again.IsSuccessStatusCode.Should().BeTrue();
        (await ApiHelpers.GetCapitalAsync(user, wallet)).Balance.Should().Be(1000m);
    }

    [Fact]
    public async Task BorrowedDebt_StaysTheDefaultAndStillAddsTheMoneyToTheCapital()
    {
        // Arrange
        HttpClient user = ClientFor(NewUserId("borrower"));
        int wallet = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m);

        // Act
        await CreateAsync(user, null, wallet, 300m);

        // Assert
        (await ApiHelpers.GetCapitalAsync(user, wallet)).Balance.Should().Be(1300m);
        (await user.GetFromJsonAsync<List<DebtResponse>>("/api/debts"))!.Single().Direction.Should().Be("Borrowed");
    }

    [Fact]
    public async Task UnknownDirection_IsRejectedAndNothingIsStored()
    {
        // Arrange
        string userId = NewUserId("invalid");
        HttpClient user = ClientFor(userId);
        int wallet = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m);

        // Act
        HttpResponseMessage response = await user.PostAsJsonAsync("/api/debts", Body("Gifted", wallet, 300m));

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ApiHelpers.GetCapitalAsync(user, wallet)).Balance.Should().Be(1000m);
        (await user.GetFromJsonAsync<List<DebtResponse>>("/api/debts")).Should().BeEmpty();
    }

    [Fact]
    public async Task LentDebt_CannotBeCreatedFromASavingsOnlyCapital()
    {
        // Arrange
        string userId = NewUserId("saver");
        HttpClient user = ClientFor(userId);
        int savings = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m);
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            Capital capital = await db.Capitals.SingleAsync(c => c.Id == savings);
            capital.OnlyForSavings = true;
            await db.SaveChangesAsync();
        }

        // Act
        HttpResponseMessage response = await user.PostAsJsonAsync("/api/debts", Body("Lent", savings, 300m));

        // Assert
        response.IsSuccessStatusCode.Should().BeFalse();
        (await response.Content.ReadAsStringAsync()).Should().Contain("Capital.ForSavingsOnly");
        (await ApiHelpers.GetCapitalAsync(user, savings)).Balance.Should().Be(1000m);
        (await user.GetFromJsonAsync<List<DebtResponse>>("/api/debts")).Should().BeEmpty();
    }

    [Fact]
    public async Task Debts_OfAnotherUser_AreNotListed()
    {
        // Arrange
        HttpClient owner = ClientFor(NewUserId("owner"));
        HttpClient stranger = ClientFor(NewUserId("stranger"));
        int wallet = await ApiHelpers.CreateCapitalAsync(owner, "UAH", 1000m);
        await CreateAsync(owner, "Lent", wallet, 300m);

        // Act
        List<DebtResponse>? seen = await stranger.GetFromJsonAsync<List<DebtResponse>>("/api/debts");

        // Assert
        seen.Should().BeEmpty();
    }

    private static object UpdateBody(
        DebtResponse debt,
        int payInto)
        => new
        {
            item = debt.Item,
            amount = debt.Amount,
            currency = debt.Currency,
            source = debt.Source,
            recipient = debt.Recipient,
            borrowedAt = debt.BorrowedAt,
            deadlineAt = debt.DeadlineAt,
            note = debt.Note,
            isPaid = true,
            payFromCapitalId = payInto
        };

    private static async Task<int> CreateAsync(
        HttpClient client,
        string? direction,
        int capitalId,
        decimal amount)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/debts", Body(direction, capitalId, amount));
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<int>();
    }

    private static object Body(
        string? direction,
        int capitalId,
        decimal amount)
        => new
        {
            item = $"Debt_{Guid.NewGuid():N}"[..12],
            amount,
            currency = "UAH",
            source = direction == "Lent" ? "Me" : "John",
            recipient = direction == "Lent" ? "John" : "Me",
            borrowedAt = "2026-01-01T00:00:00+00:00",
            deadlineAt = (string?)null,
            note = (string?)null,
            capitalId,
            direction
        };
}
