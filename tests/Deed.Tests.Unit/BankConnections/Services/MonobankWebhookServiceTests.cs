using System.Net;
using System.Text.Json;
using Deed.Application.Abstractions.Settings;
using Deed.Application.BankConnections.Service;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Tests.Common.Mocks;
using FluentAssertions;
using Microsoft.Extensions.Options;

namespace Deed.Tests.Unit.BankConnections.Services;

public sealed class MonobankWebhookServiceTests
{
    private static readonly Uri WebhookUrl = new("https://deed.example/api/bank-webhooks/monobank?key=abc");

    [Fact]
    public async Task SetWebhookAsync_Success_PostsTheUrlWithTheTokenHeader()
    {
        // Arrange
        HttpRequestMessage? captured = null;
        string? body = null;
        var service = CreateService(async (request, _) =>
        {
            captured = request;
            body = await request.Content!.ReadAsStringAsync(CancellationToken.None);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        // Act
        var result = await service.SetWebhookAsync("secret", WebhookUrl, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        captured!.Method.Should().Be(HttpMethod.Post);
        captured.RequestUri!.AbsolutePath.Should().Be("/personal/webhook");
        captured.Headers.GetValues("X-Token").Should().ContainSingle("secret");
        using var json = JsonDocument.Parse(body!);
        json.RootElement.GetProperty("webHookUrl").GetString().Should().Be(WebhookUrl.AbsoluteUri);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task SetWebhookAsync_TokenRejected_ReturnsTokenInvalid(HttpStatusCode status)
    {
        // Arrange
        var service = CreateService((_, _) => Task.FromResult(new HttpResponseMessage(status)));

        // Act
        var result = await service.SetWebhookAsync("secret", WebhookUrl, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().Contain(DomainErrors.Bank.TokenInvalid);
    }

    [Fact]
    public async Task SetWebhookAsync_TooManyRequests_ReturnsRateLimited()
    {
        // Arrange
        var service = CreateService((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.TooManyRequests)));

        // Act
        var result = await service.SetWebhookAsync("secret", WebhookUrl, CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.RateLimited);
    }

    [Fact]
    public async Task SetWebhookAsync_ServerError_ReturnsExecutionFailure()
    {
        // Arrange
        var service = CreateService((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)));

        // Act
        var result = await service.SetWebhookAsync("secret", WebhookUrl, CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.HttpClient.Execution);
    }

    [Fact]
    public void ParseWebhook_StatementItem_MapsAccountAndTransaction()
    {
        // Arrange
        var service = CreateService((_, _) => throw new InvalidOperationException());
        var body = Parse("""
            { "type": "StatementItem", "data": { "account": "acc-1", "statementItem": {
              "id": "tx1", "time": 1795680000, "description": "Silpo", "mcc": 5411, "amount": -15050, "balance": 123456, "currencyCode": 980 } } }
            """);

        // Act
        var webhook = service.ParseWebhook(body);

        // Assert
        webhook.Should().NotBeNull();
        webhook!.Account.Should().Be("acc-1");
        webhook.Transaction.ExternalId.Should().Be("mono:tx1");
        webhook.Transaction.Direction.Should().Be(BankTransactionDirection.Outgoing);
        webhook.Transaction.Amount.Should().Be(150.50m);
        webhook.Transaction.Currency.Should().Be("UAH");
        webhook.Transaction.Counterparty.Should().Be("Silpo");
        webhook.Transaction.Mcc.Should().Be(5411);
        webhook.Transaction.BalanceAfter.Should().Be(1234.56m);
    }

    [Theory]
    [InlineData("""{ "type": "Ping", "data": { "account": "a", "statementItem": { "id": "x", "amount": -100, "time": 1795680000, "currencyCode": 980 } } }""")]
    [InlineData("""{ "data": { "account": "a", "statementItem": { "id": "x", "amount": -100, "time": 1795680000, "currencyCode": 980 } } }""")]
    [InlineData("""{ "type": "StatementItem" }""")]
    [InlineData("""{ "type": "StatementItem", "data": { "statementItem": { "id": "x", "amount": -100, "time": 1795680000, "currencyCode": 980 } } }""")]
    [InlineData("""{ "type": "StatementItem", "data": { "account": "a" } }""")]
    [InlineData("""{ "type": "StatementItem", "data": { "account": "a", "statementItem": { "id": "x", "amount": 0, "time": 1795680000, "currencyCode": 980 } } }""")]
    [InlineData("""{ "type": "StatementItem", "data": { "account": "a", "statementItem": { "amount": -100, "time": 1795680000, "currencyCode": 980 } } }""")]
    [InlineData("""[1, 2]""")]
    public void ParseWebhook_NotAUsableStatementItem_ReturnsNull(string json)
    {
        // Arrange
        var service = CreateService((_, _) => throw new InvalidOperationException());

        // Act
        var webhook = service.ParseWebhook(Parse(json));

        // Assert
        webhook.Should().BeNull();
    }

    private static JsonElement Parse(string json)
    {
        using var document = JsonDocument.Parse(json);

        return document.RootElement.Clone();
    }

    private static MonobankService CreateService(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> sendAsync)
    {
        var handler = new MockHttpMessageHandler(sendAsync);
#pragma warning disable CA2000
        var client = new HttpClient(handler);
#pragma warning restore CA2000
        handler.Dispose();

        return new MonobankService(client, Options.Create(new MonobankPersonalSettings { BaseUrl = "https://api.monobank.ua" }));
    }
}
