using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;

namespace Deed.Tests.Integration.Endpoints.Capitals;

public sealed class InvalidRequestBodyEndpointTests(DeedApiFactory factory)
    : IntegrationTest(factory, "api/capitals")
{
    [Fact]
    public async Task Create_NumericCurrency_Is400WithTheReasonAndCreatesNothing()
    {
        // Arrange
        HttpClient user = ClientFor(NewUserId("badbody"));

        // Act
        HttpResponseMessage response = await user.PostAsJsonAsync("/api/capitals", new
        {
            name = "Wallet",
            balance = 100m,
            currency = 1,
            includeInTotal = true,
            onlyForSavings = false
        });

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();
        body.GetProperty("title").GetString().Should().Be("InvalidRequest");
        body.GetProperty("detail").GetString().Should().NotBeNullOrWhiteSpace();
        (await ApiHelpers.ListCapitalsAsync(user)).Should().BeEmpty();
    }
}
