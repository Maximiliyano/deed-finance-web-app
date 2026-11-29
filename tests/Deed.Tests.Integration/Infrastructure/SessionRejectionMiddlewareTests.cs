using System.Security.Claims;
using Deed.Api.Extensions;
using Deed.Api.Middlewares;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Deed.Tests.Integration.Infrastructure;

public sealed class SessionRejectionMiddlewareTests
{
    private const string CookieName = ".AspNetCore.Cookies";

    [Fact]
    public async Task Invoke_WhenCookieIsRejected_LogsWarningMarksResponseAndClearsCookie()
    {
        // Arrange
        var logs = new List<(LogLevel Level, string Message)>();
        using var host = await CreateHostAsync(logs);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/anything");
        request.Headers.Add("Cookie", $"{CookieName}=not-a-valid-ticket");

        // Act
        using var response = await host.GetTestClient().SendAsync(request);

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        response.Headers.GetValues(SessionRejectionMiddleware.ExpiredHeader).Should().ContainSingle("true");
        response.Headers.GetValues("Set-Cookie").Should().Contain(value => value.StartsWith($"{CookieName}=;"));
        logs.Should().ContainSingle(log =>
            log.Level == LogLevel.Warning && log.Message.Contains("Session cookie rejected on GET /api/anything"));
    }

    [Fact]
    public async Task Invoke_WhenThereIsNoCookie_DoesNothing()
    {
        // Arrange
        var logs = new List<(LogLevel Level, string Message)>();
        using var host = await CreateHostAsync(logs);

        // Act
        using var response = await host.GetTestClient().GetAsync("/api/anything");

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        response.Headers.Contains(SessionRejectionMiddleware.ExpiredHeader).Should().BeFalse();
        response.Headers.Contains("Set-Cookie").Should().BeFalse();
        logs.Should().BeEmpty();
    }

    [Fact]
    public async Task Invoke_WhenTicketIsExpired_LogsTheExpiryReason()
    {
        // Arrange
        var logs = new List<(LogLevel Level, string Message)>();
        using var host = await CreateHostAsync(logs);
        using var request = CreateRequest(host, DateTimeOffset.UtcNow.AddMinutes(-5));

        // Act
        using var response = await host.GetTestClient().SendAsync(request);

        // Assert
        response.Headers.GetValues(SessionRejectionMiddleware.ExpiredHeader).Should().ContainSingle("true");
        logs.Should().ContainSingle(log => log.Level == LogLevel.Warning && log.Message.Contains("Ticket expired"));
    }

    [Fact]
    public async Task Invoke_WhenTicketIsValid_DoesNothing()
    {
        // Arrange
        var logs = new List<(LogLevel Level, string Message)>();
        using var host = await CreateHostAsync(logs);
        using var request = CreateRequest(host, DateTimeOffset.UtcNow.AddHours(1));

        // Act
        using var response = await host.GetTestClient().SendAsync(request);

        // Assert
        response.StatusCode.Should().Be(System.Net.HttpStatusCode.OK);
        response.Headers.Contains(SessionRejectionMiddleware.ExpiredHeader).Should().BeFalse();
        response.Headers.Contains("Set-Cookie").Should().BeFalse();
        logs.Should().BeEmpty();
    }

    private static HttpRequestMessage CreateRequest(IHost host, DateTimeOffset expiresUtc)
    {
        var options = host.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "user-1")], "test"));
        var properties = new AuthenticationProperties { IssuedUtc = expiresUtc.AddHours(-1), ExpiresUtc = expiresUtc };
        var ticket = new AuthenticationTicket(principal, properties, CookieAuthenticationDefaults.AuthenticationScheme);

        var request = new HttpRequestMessage(HttpMethod.Get, "/api/anything");
        request.Headers.Add("Cookie", $"{CookieName}={options.TicketDataFormat.Protect(ticket)}");

        return request;
    }

    private static async Task<IHost> CreateHostAsync(List<(LogLevel Level, string Message)> logs)
    {
        var host = new HostBuilder()
            .ConfigureWebHost(web => web
                .UseTestServer()
                .ConfigureLogging(logging => logging.AddProvider(new CapturingLoggerProvider(logs)))
                .ConfigureServices(services => services.AddAuthentication().AddCookie())
                .Configure(app =>
                {
                    app.UseAuthentication();
                    app.UseSessionRejection();
                    app.Run(context => context.Response.WriteAsync("ok"));
                }))
            .Build();

        await host.StartAsync();

        return host;
    }

    private sealed class CapturingLoggerProvider(List<(LogLevel Level, string Message)> logs) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new CapturingLogger(categoryName, logs);

        public void Dispose()
        {
        }
    }

    private sealed class CapturingLogger(string category, List<(LogLevel Level, string Message)> logs) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (category.Contains(nameof(SessionRejectionMiddleware), StringComparison.Ordinal))
            {
                logs.Add((logLevel, formatter(state, exception)));
            }
        }
    }
}
