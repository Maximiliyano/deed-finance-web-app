using System.Net;
using System.Security.Claims;
using Deed.Api.Extensions;
using Deed.Application.Abstractions.Settings;
using Deed.Application.Auth;
using Deed.Domain.Constants;
using Deed.Domain.Repositories;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Deed.Tests.Integration.Infrastructure;

public sealed class ActingAsMiddlewareTests
{
    private const string Admin = "auth0|admin";
    private const string Target = "auth0|target";

    private readonly IUserDirectoryRepository _directoryMock = Substitute.For<IUserDirectoryRepository>();

    [Fact]
    public async Task Invoke_WithoutHeader_KeepsTheSignedInUser()
    {
        // Arrange
        using var host = await CreateHostAsync(Principal(admin: true));

        // Act
        using var response = await host.GetTestClient().GetAsync("/api/capitals");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Be($"{Admin}|{Admin}");
        await _directoryMock.DidNotReceive().ExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Invoke_AdminWithKnownTarget_ActsAsTheTarget()
    {
        // Arrange
        _directoryMock.ExistsAsync(Target, Arg.Any<CancellationToken>()).Returns(true);
        using var host = await CreateHostAsync(Principal(admin: true));
        using var request = CreateRequest(Target);

        // Act
        using var response = await host.GetTestClient().SendAsync(request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Be($"{Target}|{Admin}");
    }

    [Fact]
    public async Task Invoke_NonAdminWithHeader_IsForbidden()
    {
        // Arrange
        _directoryMock.ExistsAsync(Target, Arg.Any<CancellationToken>()).Returns(true);
        using var host = await CreateHostAsync(Principal(admin: false));
        using var request = CreateRequest(Target);

        // Act
        using var response = await host.GetTestClient().SendAsync(request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Acting.Forbidden");
        await _directoryMock.DidNotReceive().ExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Invoke_AdminWithUnknownTarget_ReturnsNotFound()
    {
        // Arrange
        _directoryMock.ExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(false);
        using var host = await CreateHostAsync(Principal(admin: true));
        using var request = CreateRequest("auth0|nobody");

        // Act
        using var response = await host.GetTestClient().SendAsync(request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Acting.NotFound");
    }

    [Fact]
    public async Task Invoke_AdminActingAsSystemUser_IsRejected()
    {
        // Arrange
        using var host = await CreateHostAsync(Principal(admin: true));
        using var request = CreateRequest(SystemUser.Name);

        // Act
        using var response = await host.GetTestClient().SendAsync(request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        await _directoryMock.DidNotReceive().ExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Invoke_AdminActingAsThemselves_KeepsTheirOwnIdentity()
    {
        // Arrange
        using var host = await CreateHostAsync(Principal(admin: true));
        using var request = CreateRequest(Admin);

        // Act
        using var response = await host.GetTestClient().SendAsync(request);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).Should().Be($"{Admin}|{Admin}");
        await _directoryMock.DidNotReceive().ExistsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    private static HttpRequestMessage CreateRequest(string actingAs)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, "/api/capitals");
        request.Headers.Add(AuthConstants.ActingAsHeader, actingAs);

        return request;
    }

    private static ClaimsPrincipal Principal(bool admin)
    {
        List<Claim> claims = [new(AuthClaimTypes.Sub, Admin)];

        if (admin)
        {
            claims.Add(new Claim(ClaimTypes.Role, AuthRolesConstants.Admin));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
    }

    private async Task<IHost> CreateHostAsync(ClaimsPrincipal principal)
    {
        var host = new HostBuilder()
            .ConfigureWebHost(web => web
                .UseTestServer()
                .ConfigureServices(services =>
                {
                    services.AddLogging();
                    services.AddHttpContextAccessor();
                    services.AddSingleton(_directoryMock);
                    services.AddScoped<IUser, User>();
                    services.AddSingleton(Options.Create(new AuthSettings
                    {
                        Audience = "audience",
                        Domain = "domain",
                        ClientId = "client",
                        ClientSecret = "secret",
                        RolesClaim = AuthClaimTypes.Role
                    }));
                })
                .Configure(app =>
                {
                    app.Use((context, next) =>
                    {
                        context.User = principal;
                        return next();
                    });
                    app.UseActingAs();
                    app.Run(context =>
                    {
                        var user = context.RequestServices.GetRequiredService<IUser>();

                        return context.Response.WriteAsync($"{user.Id}|{user.ActorId}");
                    });
                }))
            .Build();

        await host.StartAsync();

        return host;
    }
}
