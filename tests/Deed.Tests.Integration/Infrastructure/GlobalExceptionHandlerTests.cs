using System.Text.Json;
using Deed.Api.Middlewares;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using NSubstitute;

namespace Deed.Tests.Integration.Infrastructure;

public sealed class GlobalExceptionHandlerTests
{
    [Fact]
    public async Task TryHandleAsync_UnreadableBody_Is400WithTheReasonOutsideProduction()
    {
        // Arrange
        GlobalExceptionHandler handler = Create(Environments.Development);
        DefaultHttpContext context = Context();
        BadHttpRequestException exception = new("Failed to read parameter \"CreateCapitalRequest request\" from the request body as JSON.");

        // Act
        bool handled = await handler.TryHandleAsync(context, exception, CancellationToken.None);

        // Assert
        handled.Should().BeTrue();
        context.Response.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
        JsonElement body = await ReadAsync(context);
        body.GetProperty("title").GetString().Should().Be("InvalidRequest");
        body.GetProperty("detail").GetString().Should().Contain("Failed to read parameter");
    }

    [Fact]
    public async Task TryHandleAsync_JsonException_Is400()
    {
        // Arrange
        GlobalExceptionHandler handler = Create("Testing");
        DefaultHttpContext context = Context();

        // Act
        await handler.TryHandleAsync(context, new JsonException("bad"), CancellationToken.None);

        // Assert
        context.Response.StatusCode.Should().Be(StatusCodes.Status400BadRequest);
    }

    [Fact]
    public async Task TryHandleAsync_UnexpectedException_Is500WithTheCauseOutsideProduction()
    {
        // Arrange
        GlobalExceptionHandler handler = Create("Testing");
        DefaultHttpContext context = Context();
        InvalidOperationException exception = new("outer", new ArgumentException("inner cause"));

        // Act
        await handler.TryHandleAsync(context, exception, CancellationToken.None);

        // Assert
        context.Response.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
        JsonElement body = await ReadAsync(context);
        body.GetProperty("detail").GetString().Should().Contain("outer").And.Contain("inner cause");
    }

    [Fact]
    public async Task TryHandleAsync_InProduction_NeverExposesTheDetail()
    {
        // Arrange
        GlobalExceptionHandler handler = Create(Environments.Production);
        DefaultHttpContext context = Context();

        // Act
        await handler.TryHandleAsync(context, new InvalidOperationException("secret connection string"), CancellationToken.None);

        // Assert
        context.Response.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
        JsonElement body = await ReadAsync(context);
        body.TryGetProperty("detail", out _).Should().BeFalse();
        context.Response.Body.Position = 0;
        (await new StreamReader(context.Response.Body).ReadToEndAsync()).Should().NotContain("secret");
    }

    [Fact]
    public async Task TryHandleAsync_CancelledRequest_Is499()
    {
        // Arrange
        GlobalExceptionHandler handler = Create("Testing");
        DefaultHttpContext context = Context();

        // Act
        await handler.TryHandleAsync(context, new OperationCanceledException(), CancellationToken.None);

        // Assert
        context.Response.StatusCode.Should().Be(StatusCodes.Status499ClientClosedRequest);
    }

    private static GlobalExceptionHandler Create(string environmentName)
    {
        IHostEnvironment environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(environmentName);

        return new GlobalExceptionHandler(environment);
    }

    private static DefaultHttpContext Context()
        => new()
        {
            RequestServices = new ServiceCollection().AddLogging().AddOptions().BuildServiceProvider(),
            Response = { Body = new MemoryStream() }
        };

    private static async Task<JsonElement> ReadAsync(DefaultHttpContext context)
    {
        context.Response.Body.Position = 0;

        using JsonDocument document = await JsonDocument.ParseAsync(context.Response.Body);

        return document.RootElement.Clone();
    }
}
