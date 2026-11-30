using System.Net;
using System.Net.Http.Json;
using Deed.Application.Users.Responses;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;

namespace Deed.Tests.Integration.Endpoints.Users;

public sealed class UserSearchEndpointTests(DeedApiFactory factory)
    : IntegrationTest(factory, "api/users/search")
{
    [Fact]
    public async Task Search_FindsOtherUsersByEmailAndHidesTheFullAddress()
    {
        // Arrange
        string token = Guid.NewGuid().ToString("N")[..10];
        string searcherId = NewUserId("searcher");
        string targetId = NewUserId("target");
        HttpClient searcher = ClientFor(searcherId, $"searcher.{token}@example.com");
        HttpClient target = ClientFor(targetId, $"target.{token}@example.com");
        await ApiHelpers.SaveSettingsAsync(searcher);
        await ApiHelpers.SaveSettingsAsync(target);

        // Act
        HttpResponseMessage tooShort = await searcher.GetAsync("/api/users/search?term=ta");

        // Assert
        tooShort.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Act
        List<UserSearchResponse>? found = await searcher.GetFromJsonAsync<List<UserSearchResponse>>($"/api/users/search?term=target.{token}");

        // Assert
        UserSearchResponse match = found.Should().ContainSingle().Subject;
        match.UserId.Should().Be(targetId);
        match.Label.Should().Be("ta***@example.com");
        match.Label.Should().NotContain(token);

        // Act
        List<UserSearchResponse>? partial = await searcher.GetFromJsonAsync<List<UserSearchResponse>>($"/api/users/search?term={token}");

        // Assert
        partial.Should().HaveCount(1, "the searcher never finds themselves");
        partial![0].UserId.Should().Be(targetId);

        // Act
        List<UserSearchResponse>? nobody = await searcher.GetFromJsonAsync<List<UserSearchResponse>>($"/api/users/search?term=nobody-{token}");

        // Assert
        nobody.Should().BeEmpty();
    }

    [Fact]
    public async Task Search_ExcludesUsersWhoNeverSavedAnEmail()
    {
        // Arrange
        string token = Guid.NewGuid().ToString("N")[..10];
        HttpClient searcher = ClientFor(NewUserId("searcher"), $"searcher.{token}@example.com");
        HttpClient silent = ClientFor(NewUserId("silent"), $"silent.{token}@example.com");
        await ApiHelpers.CreateCapitalAsync(silent, "UAH", 10m);

        // Act
        List<UserSearchResponse>? found = await searcher.GetFromJsonAsync<List<UserSearchResponse>>($"/api/users/search?term=silent.{token}");

        // Assert
        found.Should().BeEmpty();
    }
}
