using System.Net;
using Deed.Api.Middlewares;
using Deed.Application.Abstractions.Settings;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Deed.Tests.Integration.Infrastructure;

public sealed class ClientAddressTests
{
    private const string Key = "proxy-secret";

    [Fact]
    public void Resolve_ForwardedAddressWithTheProxyKey_IsTrusted()
    {
        // Arrange
        DefaultHttpContext context = ContextWith(Key, "203.0.113.7", Key);

        // Act
        string address = ClientAddress.Resolve(context);

        // Assert
        address.Should().Be("203.0.113.7");
    }

    [Theory]
    [InlineData("wrong")]
    [InlineData(null)]
    public void Resolve_ForwardedAddressWithoutAValidProxyKey_IsIgnored(string? providedKey)
    {
        // Arrange
        DefaultHttpContext context = ContextWith(Key, "203.0.113.7", providedKey);

        // Act
        string address = ClientAddress.Resolve(context);

        // Assert
        address.Should().Be("198.51.100.20");
    }

    [Fact]
    public void Resolve_WithoutAConfiguredKey_AlwaysUsesTheConnectionAddress()
    {
        // Arrange
        DefaultHttpContext context = ContextWith(null, "203.0.113.7", "anything");

        // Act
        string address = ClientAddress.Resolve(context);

        // Assert
        address.Should().Be("198.51.100.20");
    }

    private static DefaultHttpContext ContextWith(
        string? configuredKey,
        string forwarded,
        string? providedKey)
    {
        ServiceCollection services = new();
        services.AddSingleton(Options.Create(new ProxySettings { Key = configuredKey }));

        DefaultHttpContext context = new() { RequestServices = services.BuildServiceProvider() };
        context.Connection.RemoteIpAddress = IPAddress.Parse("198.51.100.20");
        context.Request.Headers[ProxyHeaders.ClientIp] = forwarded;

        if (providedKey is not null)
        {
            context.Request.Headers[ProxyHeaders.ProxyKey] = providedKey;
        }

        return context;
    }
}
