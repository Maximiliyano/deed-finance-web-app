using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;

namespace Deed.Tests.Integration.Endpoints.User;

public sealed class ProfilePictureEndpointTests(DeedApiFactory factory)
    : IntegrationTest(factory, "api/users/me")
{
    private const string FirstPicture = "https://pictures.example/first.png";
    private const string SecondPicture = "https://pictures.example/second.png";

    [Fact]
    public async Task Me_AccountsWithDifferentPictures_GetDifferentPictureUrls()
    {
        // Arrange
        HttpClient first = ClientFor(NewUserId("first"), picture: FirstPicture);
        HttpClient second = ClientFor(NewUserId("second"), picture: SecondPicture);
        HttpClient firstAgain = ClientFor(NewUserId("third"), picture: FirstPicture);

        // Act
        string? firstUrl = await PictureUrlAsync(first);
        string? secondUrl = await PictureUrlAsync(second);
        string? sameAsFirst = await PictureUrlAsync(firstAgain);

        // Assert
        firstUrl.Should().StartWith("api/users/me/picture?v=");
        secondUrl.Should().StartWith("api/users/me/picture?v=");
        firstUrl.Should().NotBe(secondUrl);
        sameAsFirst.Should().Be(firstUrl);
    }

    [Fact]
    public async Task Me_WithoutAPictureClaim_HasNoPictureUrlAndTheEndpointAnswersNotFound()
    {
        // Arrange
        HttpClient user = ClientFor(NewUserId("plain"));

        // Act
        string? url = await PictureUrlAsync(user);
        HttpResponseMessage picture = await user.GetAsync("/api/users/me/picture");

        // Assert
        url.Should().BeNull();
        picture.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Picture_IsRevalidatedInsteadOfCachedAndOnlyNotModifiedForTheSameImage()
    {
        // Arrange
        HttpClient user = ClientFor(NewUserId("owner"), picture: FirstPicture);
        HttpClient other = ClientFor(NewUserId("other"), picture: SecondPicture);

        // Act
        HttpResponseMessage response = await user.GetAsync("/api/users/me/picture");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.Private.Should().BeTrue();
        response.Headers.CacheControl.NoCache.Should().BeTrue();
        response.Headers.CacheControl.MaxAge.Should().BeNull();
        response.Headers.Vary.Should().Contain("Cookie");
        EntityTagHeaderValue tag = response.Headers.ETag!;
        tag.Should().NotBeNull();

        // Act
        using HttpRequestMessage revalidate = new(HttpMethod.Get, "/api/users/me/picture");
        revalidate.Headers.IfNoneMatch.Add(tag);
        HttpResponseMessage notModified = await user.SendAsync(revalidate);

        // Assert
        notModified.StatusCode.Should().Be(HttpStatusCode.NotModified);

        // Act
        using HttpRequestMessage otherAccount = new(HttpMethod.Get, "/api/users/me/picture");
        otherAccount.Headers.IfNoneMatch.Add(tag);
        HttpResponseMessage otherResponse = await other.SendAsync(otherAccount);

        // Assert
        otherResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        otherResponse.Headers.ETag!.Tag.Should().NotBe(tag.Tag);
    }

    private static async Task<string?> PictureUrlAsync(HttpClient client)
    {
        HttpResponseMessage response = await client.GetAsync("/api/users/me");
        response.EnsureSuccessStatusCode();
        JsonElement body = await response.Content.ReadFromJsonAsync<JsonElement>();

        return body.TryGetProperty("pictureUrl", out JsonElement url) && url.ValueKind == JsonValueKind.String
            ? url.GetString()
            : null;
    }
}
