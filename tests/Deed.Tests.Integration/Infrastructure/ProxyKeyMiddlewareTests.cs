using Deed.Api.Middlewares;
using Deed.Application.Abstractions.Settings;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace Deed.Tests.Integration.Infrastructure;

public sealed class ProxyKeyMiddlewareTests
{
    private const string Key = "proxy-secret";

    [Theory]
    [InlineData("/api/capitals", false)]
    [InlineData("/api/bank-connections", false)]
    [InlineData("/api/bank-webhooksX/monobank", false)]
    [InlineData("/health", false)]
    [InlineData("/health/live", true)]
    [InlineData("/api/bank-webhooks/monobank", true)]
    [InlineData("/API/BANK-WEBHOOKS/MONOBANK", true)]
    public async Task Invoke_RequestWithoutTheProxyKey_IsOnlyLetThroughForProbeAndWebhookRoutes(
        string path,
        bool allowed)
    {
        // Arrange
        bool reached = false;
        ProxyKeyMiddleware middleware = Create(_ =>
        {
            reached = true;
            return Task.CompletedTask;
        });
        DefaultHttpContext context = new();
        context.Request.Path = path;

        // Act
        await middleware.Invoke(context);

        // Assert
        reached.Should().Be(allowed);
        context.Response.StatusCode.Should().Be(allowed ? StatusCodes.Status200OK : StatusCodes.Status403Forbidden);
    }

    [Fact]
    public async Task Invoke_RegularRouteWithTheProxyKey_IsLetThrough()
    {
        // Arrange
        bool reached = false;
        ProxyKeyMiddleware middleware = Create(_ =>
        {
            reached = true;
            return Task.CompletedTask;
        });
        DefaultHttpContext context = new();
        context.Request.Path = "/api/capitals";
        context.Request.Headers[ProxyHeaders.ProxyKey] = Key;

        // Act
        await middleware.Invoke(context);

        // Assert
        reached.Should().BeTrue();
    }

    [Fact]
    public async Task Invoke_RegularRouteWithAWrongProxyKey_IsRejected()
    {
        // Arrange
        bool reached = false;
        ProxyKeyMiddleware middleware = Create(_ =>
        {
            reached = true;
            return Task.CompletedTask;
        });
        DefaultHttpContext context = new();
        context.Request.Path = "/api/capitals";
        context.Request.Headers[ProxyHeaders.ProxyKey] = "wrong";

        // Act
        await middleware.Invoke(context);

        // Assert
        reached.Should().BeFalse();
        context.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
    }

    private static ProxyKeyMiddleware Create(RequestDelegate next)
        => new(next, Options.Create(new ProxySettings { Key = Key }));
}
