using System.Net;
using System.Net.Http.Json;
using Deed.Application.AdminUsers.Responses;
using Deed.Application.Auth;
using Deed.Domain.Constants;
using Deed.Domain.Entities;
using Deed.Infrastructure.Persistence;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Deed.Tests.Integration.Endpoints.Admin;

public sealed class AdminUsersEndpointTests(DeedApiFactory factory)
    : IntegrationTest(factory, "api/admin/users")
{
    [Fact]
    public async Task ListUsers_IsOnlyAvailableToAdministrators()
    {
        // Arrange
        HttpClient user = ClientFor(NewUserId("user"));
        HttpClient admin = ClientFor(NewUserId("admin"), admin: true);

        // Act
        HttpResponseMessage asUser = await user.GetAsync("/api/admin/users");
        HttpResponseMessage asAdmin = await admin.GetAsync("/api/admin/users");

        // Assert
        asUser.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        asAdmin.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ListUsers_ShowsUsersWithTheirDataCounts()
    {
        // Arrange
        string token = Guid.NewGuid().ToString("N")[..10];
        string userId = NewUserId("listed");
        HttpClient user = ClientFor(userId, $"listed.{token}@example.com");
        HttpClient admin = ClientFor(NewUserId("admin"), admin: true);
        await ApiHelpers.SaveSettingsAsync(user);
        await ApiHelpers.CreateCapitalAsync(user, "UAH", 100m);
        await ApiHelpers.CreateCapitalAsync(user, "USD", 5m);

        // Act
        AdminUsersPageResponse? page = await admin.GetFromJsonAsync<AdminUsersPageResponse>($"/api/admin/users?search={token}");

        // Assert
        page.Should().NotBeNull();
        page!.Total.Should().Be(1);
        AdminUserResponse listed = page.Items.Should().ContainSingle().Subject;
        listed.UserId.Should().Be(userId);
        listed.Email.Should().Be($"listed.{token}@example.com");
        listed.Counts.Capitals.Should().Be(2);
        listed.Counts.Expenses.Should().Be(0);

        // Act
        HttpResponseMessage invalidPaging = await admin.GetAsync("/api/admin/users?pageSize=1000");

        // Assert
        invalidPaging.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ListUsers_NeverIncludesTheCallingAdminStepByStep()
    {
        // Arrange
        string token = Guid.NewGuid().ToString("N")[..10];
        string adminId = NewUserId("admin");
        string otherId = NewUserId("other");
        HttpClient admin = ClientFor(adminId, $"admin.{token}@example.com", admin: true);
        HttpClient other = ClientFor(otherId, $"other.{token}@example.com");
        await ApiHelpers.SaveSettingsAsync(admin);
        await ApiHelpers.CreateCapitalAsync(admin, "UAH", 100m);

        // Act
        AdminUsersPageResponse? onlyAdmin = await admin.GetFromJsonAsync<AdminUsersPageResponse>($"/api/admin/users?search={token}");

        // Assert
        onlyAdmin.Should().NotBeNull();
        onlyAdmin!.Total.Should().Be(0);
        onlyAdmin.Items.Should().BeEmpty();

        // Arrange
        await ApiHelpers.SaveSettingsAsync(other);
        await ApiHelpers.CreateCapitalAsync(other, "USD", 5m);

        // Act
        AdminUsersPageResponse? withOther = await admin.GetFromJsonAsync<AdminUsersPageResponse>($"/api/admin/users?search={token}");

        // Assert
        withOther!.Total.Should().Be(1);
        withOther.Items.Should().ContainSingle(u => u.UserId == otherId);
        withOther.Items.Should().NotContain(u => u.UserId == adminId);

        // Act
        HttpClient actingAdmin = ClientFor(adminId, $"admin.{token}@example.com", admin: true, actingAs: otherId);
        AdminUsersPageResponse? whileActing = await actingAdmin.GetFromJsonAsync<AdminUsersPageResponse>($"/api/admin/users?search={token}");

        // Assert
        whileActing!.Items.Should().ContainSingle(u => u.UserId == otherId);
        whileActing.Items.Should().NotContain(u => u.UserId == adminId);
    }

    [Fact]
    public async Task ActingAs_LetsAnAdminSeeAndChangeTheDataOfAnotherUserStepByStep()
    {
        // Arrange
        string userId = NewUserId("owner");
        string adminId = NewUserId("admin");
        HttpClient owner = ClientFor(userId, "owner@example.com");
        HttpClient admin = ClientFor(adminId, "admin@example.com", admin: true);
        HttpClient actingAdmin = ClientFor(adminId, "admin@example.com", admin: true, actingAs: userId);
        int ownerCapital = await ApiHelpers.CreateCapitalAsync(owner, "UAH", 100m, "Wallet");

        // Act
        List<Deed.Application.Capitals.Responses.CapitalResponse> adminOwn = await ApiHelpers.ListCapitalsAsync(admin);
        List<Deed.Application.Capitals.Responses.CapitalResponse> seenWhileActing = await ApiHelpers.ListCapitalsAsync(actingAdmin);

        // Assert
        adminOwn.Should().NotContain(c => c.Id == ownerCapital);
        seenWhileActing.Should().ContainSingle(c => c.Id == ownerCapital && c.Name == "Wallet");

        // Act
        int createdWhileActing = await ApiHelpers.CreateCapitalAsync(actingAdmin, "USD", 7m, "Added by admin");

        // Assert
        (await ApiHelpers.ListCapitalsAsync(owner)).Should().Contain(c => c.Id == createdWhileActing);
        (await ApiHelpers.ListCapitalsAsync(admin)).Should().NotContain(c => c.Id == createdWhileActing);
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            Capital created = await db.Capitals.SingleAsync(c => c.Id == createdWhileActing);
            created.CreatedBy.Should().Be(userId);
        }

        // Act
        HttpResponseMessage update = await actingAdmin.PutAsJsonAsync($"/api/capitals/{ownerCapital}", new
        {
            name = "Wallet",
            balance = 250m,
            currency = "UAH",
            includeInTotal = true,
            onlyForSavings = false
        });

        // Assert
        update.IsSuccessStatusCode.Should().BeTrue();
        (await ApiHelpers.GetCapitalAsync(owner, ownerCapital)).Balance.Should().Be(250m);
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            Capital updated = await db.Capitals.SingleAsync(c => c.Id == ownerCapital);
            updated.CreatedBy.Should().Be(userId);
            updated.UpdatedBy.Should().Be(adminId);
        }
    }

    [Fact]
    public async Task ActingAs_RejectsNonAdminsUnknownUsersAndTheSystemUser()
    {
        // Arrange
        string targetId = NewUserId("target");
        string adminId = NewUserId("admin");
        HttpClient target = ClientFor(targetId);
        await ApiHelpers.CreateCapitalAsync(target, "UAH", 10m);
        HttpClient nonAdmin = ClientFor(NewUserId("intruder"), actingAs: targetId);
        HttpClient unknownTarget = ClientFor(adminId, admin: true, actingAs: NewUserId("nobody"));
        HttpClient systemTarget = ClientFor(adminId, admin: true, actingAs: SystemUser.Name);

        // Act
        HttpResponseMessage asNonAdmin = await nonAdmin.PostAsJsonAsync("/api/capitals/all", new { });
        HttpResponseMessage asUnknown = await unknownTarget.PostAsJsonAsync("/api/capitals/all", new { });
        HttpResponseMessage asSystem = await systemTarget.PostAsJsonAsync("/api/capitals/all", new { });

        // Assert
        asNonAdmin.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await asNonAdmin.Content.ReadAsStringAsync()).Should().Contain("Acting.Forbidden");
        asUnknown.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await asUnknown.Content.ReadAsStringAsync()).Should().Contain("Acting.NotFound");
        asSystem.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await asSystem.Content.ReadAsStringAsync()).Should().Contain("Acting.Invalid");
    }

    [Fact]
    public async Task ActingAs_NeverOverwritesTheTargetEmail()
    {
        // Arrange
        string userId = NewUserId("owner");
        string adminId = NewUserId("admin");
        HttpClient owner = ClientFor(userId, "owner@example.com");
        HttpClient actingAdmin = ClientFor(adminId, "admin@example.com", admin: true, actingAs: userId);
        await ApiHelpers.SaveSettingsAsync(owner, "UAH");

        // Act
        await ApiHelpers.SaveSettingsAsync(actingAdmin, "USD");
        HttpResponseMessage me = await actingAdmin.GetAsync("/api/users/me");

        // Assert
        me.StatusCode.Should().Be(HttpStatusCode.OK);
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        UserSettings settings = await db.UserSettings.SingleAsync(s => s.CreatedBy == userId);
        settings.Currency.Should().Be(Deed.Domain.Enums.CurrencyType.USD);
        settings.Email.Should().Be("owner@example.com");
    }

    [Fact]
    public async Task ActingAs_IsIgnoredForAdminEndpointsAndOwnIdentity()
    {
        // Arrange
        string userId = NewUserId("owner");
        string adminId = NewUserId("admin");
        HttpClient owner = ClientFor(userId);
        await ApiHelpers.CreateCapitalAsync(owner, "UAH", 10m);
        HttpClient selfActing = ClientFor(adminId, admin: true, actingAs: adminId);

        // Act
        List<Deed.Application.Capitals.Responses.CapitalResponse> capitals = await ApiHelpers.ListCapitalsAsync(selfActing);
        HttpResponseMessage list = await selfActing.GetAsync("/api/admin/users");

        // Assert
        capitals.Should().NotContain(c => c.CreatedBy == userId);
        list.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
