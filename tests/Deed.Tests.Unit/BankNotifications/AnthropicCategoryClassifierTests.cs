using System.Net;
using System.Text;
using System.Text.Json;
using Deed.Application.Abstractions.Settings;
using Deed.Application.BankNotifications.Ai;
using Deed.Tests.Common.Mocks;
using FluentAssertions;
using Microsoft.Extensions.Options;

namespace Deed.Tests.Unit.BankNotifications;

public sealed class AnthropicCategoryClassifierTests
{
    private static readonly string[] Categories = ["Groceries", "Cafes", "Transport"];

    [Fact]
    public async Task ClassifyAsync_ValidAnswer_ReturnsTheListedCategoryAndSendsKeyVersionAndOnlyTheTransactionText()
    {
        // Arrange
        HttpRequestMessage? captured = null;
        string? body = null;
        var classifier = Create(async (request, _) =>
        {
            captured = request;
            body = await request.Content!.ReadAsStringAsync(CancellationToken.None);

            return Answer("cafes");
        });

        // Act
        var result = await classifier.ClassifyAsync(new CategoryClassificationRequest("Aroma Kava", "Card payment", 5814, true, Categories), CancellationToken.None);

        // Assert
        result.Should().Be("Cafes");
        captured!.Method.Should().Be(HttpMethod.Post);
        captured.RequestUri.Should().Be(new Uri("https://api.example.test/v1/messages"));
        captured.Headers.GetValues("x-api-key").Should().Equal("secret-key");
        captured.Headers.GetValues("anthropic-version").Should().Equal("2023-06-01");

        using var json = JsonDocument.Parse(body!);
        json.RootElement.GetProperty("model").GetString().Should().Be("test-model");
        var user = json.RootElement.GetProperty("messages")[0].GetProperty("content").GetString()!;
        user.Should().Contain("Aroma Kava").And.Contain("5814").And.Contain("expense").And.Contain("Groceries");
        user.Should().NotContain("owner").And.NotContain("UAH");
    }

    [Theory]
    [InlineData("NONE")]
    [InlineData("none.")]
    [InlineData("")]
    [InlineData("Entertainment")]
    [InlineData("I think this is Groceries because")]
    public async Task ClassifyAsync_NoneOrUnlistedAnswer_ReturnsNull(string answer)
    {
        // Arrange
        var classifier = Create((_, _) => Task.FromResult(Answer(answer)));

        // Act
        var result = await classifier.ClassifyAsync(new CategoryClassificationRequest("X", null, null, false, Categories), CancellationToken.None);

        // Assert
        result.Should().BeNull();
    }

    [Theory]
    [InlineData("\"Transport\"", "Transport")]
    [InlineData("  `Groceries`. ", "Groceries")]
    public void Match_TrimsQuotesAndPunctuation(
        string answer,
        string expected)
    {
        // Act
        var result = AnthropicCategoryClassifier.Match(answer, Categories);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task ClassifyAsync_ErrorStatus_Throws(HttpStatusCode status)
    {
        // Arrange
        var classifier = Create((_, _) => Task.FromResult(new HttpResponseMessage(status)));

        // Act
        var act = () => classifier.ClassifyAsync(new CategoryClassificationRequest("X", null, null, true, Categories), CancellationToken.None);

        // Assert
        await act.Should().ThrowAsync<HttpRequestException>();
    }

    [Fact]
    public async Task ClassifyAsync_ResponseWithoutContent_ReturnsNull()
    {
        // Arrange
        var classifier = Create((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{ "content": [] }""", Encoding.UTF8, "application/json")
        }));

        // Act
        var result = await classifier.ClassifyAsync(new CategoryClassificationRequest("X", null, null, true, Categories), CancellationToken.None);

        // Assert
        result.Should().BeNull();
    }

    private static AnthropicCategoryClassifier Create(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send)
    {
        var handler = new MockHttpMessageHandler(send);
#pragma warning disable CA2000
        var client = new HttpClient(handler) { BaseAddress = new Uri("https://api.example.test") };
#pragma warning restore CA2000
        handler.Dispose();

        return new AnthropicCategoryClassifier(
            client,
            Options.Create(new AnthropicSettings
            {
                Enabled = true,
                ApiKey = "secret-key",
                BaseUrl = "https://api.example.test",
                Model = "test-model",
                TimeoutSeconds = 5,
                MaxCallsPerRequest = 5
            }));
    }

    private static HttpResponseMessage Answer(string text)
        => new(HttpStatusCode.OK)
        {
            Content = new StringContent(
                JsonSerializer.Serialize(new { content = new[] { new { type = "text", text } } }),
                Encoding.UTF8,
                "application/json")
        };
}
