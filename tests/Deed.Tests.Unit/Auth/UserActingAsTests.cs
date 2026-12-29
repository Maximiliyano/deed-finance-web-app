using System.Security.Claims;
using Deed.Application.Abstractions.Settings;
using Deed.Application.Auth;
using Deed.Domain.Constants;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Deed.Tests.Unit.Auth;

public sealed class UserActingAsTests
{
    [Fact]
    public void Id_WithoutActingTarget_IsTheSignedInUser()
    {
        // Arrange
        var user = CreateUser(Principal("auth0|admin", admin: true));

        // Act
        var id = user.Id;

        // Assert
        id.Should().Be("auth0|admin");
        user.ActorId.Should().Be("auth0|admin");
        user.IsImpersonating.Should().BeFalse();
    }

    [Fact]
    public void Id_WithActingTarget_IsTheTargetWhileActorStaysTheAdmin()
    {
        // Arrange
        var user = CreateUser(Principal("auth0|admin", admin: true), "auth0|target");

        // Act
        var id = user.Id;

        // Assert
        id.Should().Be("auth0|target");
        user.ActorId.Should().Be("auth0|admin");
        user.IsImpersonating.Should().BeTrue();
    }

    [Fact]
    public void Id_AnonymousCallerWithActingTarget_StaysSystem()
    {
        // Arrange
        var user = CreateUser(new ClaimsPrincipal(new ClaimsIdentity()), "auth0|target");

        // Act
        var id = user.Id;

        // Assert
        id.Should().Be(SystemUser.Name);
        user.IsImpersonating.Should().BeFalse();
        user.IsAdmin.Should().BeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IsAdmin_ReflectsTheAdminRole(bool admin)
    {
        // Arrange
        var user = CreateUser(Principal("auth0|someone", admin));

        // Act
        var result = user.IsAdmin;

        // Assert
        result.Should().Be(admin);
    }

    private static ClaimsPrincipal Principal(
        string sub,
        bool admin)
    {
        List<Claim> claims = [new(AuthClaimTypes.Sub, sub)];

        if (admin)
        {
            claims.Add(new Claim(ClaimTypes.Role, AuthRolesConstants.Admin));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
    }

    private static User CreateUser(
        ClaimsPrincipal principal,
        string? actingAs = null)
    {
        var context = new DefaultHttpContext { User = principal };

        if (actingAs is not null)
        {
            context.Items[AuthConstants.ActingAsItemKey] = actingAs;
        }

        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(context);

        var settings = Options.Create(new AuthSettings
        {
            Audience = "audience",
            Domain = "domain",
            ClientId = "client",
            ClientSecret = "secret",
            RolesClaim = AuthClaimTypes.Role
        });

        return new User(accessor, settings);
    }
}
