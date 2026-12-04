using System.Net.Http.Json;
using Deed.Application.Auth;
using Microsoft.Extensions.DependencyInjection;

namespace Deed.Tests.Integration.Infrastructure;

[Collection("Integration")]
public abstract class IntegrationTest
{
    protected readonly HttpClient Client;

    private readonly DeedApiFactory _factory;
    private readonly string _endpointPath;

    protected IntegrationTest(
        DeedApiFactory factory,
        string endpointPath)
    {
        _factory = factory;

        Client = factory.CreateClient();

        _endpointPath = endpointPath;
    }

    protected static string NewUserId(string prefix) => $"{prefix}-{Guid.NewGuid().ToString("N")[..10]}";

    protected HttpClient ClientFor(
        string userId,
        string? email = null,
        bool admin = false,
        string? actingAs = null,
        string? picture = null)
    {
        HttpClient client = _factory.CreateClient();

        client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, userId);

        if (picture is not null)
        {
            client.DefaultRequestHeaders.Add(TestAuthHandler.PictureHeader, picture);
        }

        if (email is not null)
        {
            client.DefaultRequestHeaders.Add(TestAuthHandler.EmailHeader, email);
        }

        if (admin)
        {
            client.DefaultRequestHeaders.Add(TestAuthHandler.RoleHeader, AuthRolesConstants.Admin);
        }

        if (actingAs is not null)
        {
            client.DefaultRequestHeaders.Add(AuthConstants.ActingAsHeader, actingAs);
        }

        return client;
    }

    protected IServiceScope CreateDbScope() => _factory.Services.CreateScope();

    protected async Task<TResponse> ExecutePostAsync<TRequest, TResponse>(
        TRequest request,
        string? path = "")
        where TRequest : class
    {
        HttpResponseMessage httpResponseMessage = await Client.PostAsJsonAsync($"{_endpointPath}/{path}", request);

        httpResponseMessage.EnsureSuccessStatusCode();

        TResponse? response = await httpResponseMessage.Content.ReadFromJsonAsync<TResponse>();

        ArgumentNullException.ThrowIfNull(response);

        return response;
    }

    protected async Task<TResponse?> ExecuteGetAsync<TResponse>(string? path = "")
        where TResponse : class
    {
        HttpResponseMessage httpResponseMessage = await Client.GetAsync($"{_endpointPath}/{path}");

        httpResponseMessage.EnsureSuccessStatusCode();

        return await httpResponseMessage.Content.ReadFromJsonAsync<TResponse>();
    }
}
