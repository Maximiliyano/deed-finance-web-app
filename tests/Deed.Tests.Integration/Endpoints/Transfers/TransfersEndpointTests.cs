using System.Net;
using System.Net.Http.Json;
using Deed.Application.Capitals.Requests;
using Deed.Application.Capitals.Responses;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;

namespace Deed.Tests.Integration.Endpoints.Transfers;

public sealed class TransfersEndpointTests(DeedApiFactory factory) : IntegrationTest(factory, "api/transfers")
{
    private async Task<int> CreateCapitalAsync()
    {
        HttpResponseMessage response = await Client.PostAsJsonAsync("/api/capitals", new
        {
            name = $"Cap_{Guid.NewGuid().ToString("N")[..8]}",
            balance = 5000m,
            currency = "UAH",
            includeInTotal = true,
            onlyForSavings = false
        });
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<int>();
    }

    private async Task<int> CreateTransferAsync()
    {
        int sourceId = await CreateCapitalAsync();
        int destId = await CreateCapitalAsync();

        HttpResponseMessage response = await Client.PostAsJsonAsync("/api/transfers", new
        {
            sourceCapitalId = sourceId,
            destinationCapitalId = destId,
            amount = 100m,
            destinationAmount = 100m
        });
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<int>();
    }

    [Fact]
    public async Task CreateTransfer_ReturnsId()
    {
        int id = await CreateTransferAsync();

        id.Should().BeGreaterThan(0);
    }

    private async Task<int> CreateCapitalAsync(
        string currency,
        decimal balance)
    {
        CreateCapitalRequest request = new($"{currency}_{Guid.NewGuid().ToString("N")[..8]}", balance, currency, true, false);
        HttpResponseMessage response = await Client.PostAsJsonAsync("/api/capitals", request);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<int>();
    }

    [Fact]
    public async Task CrossCurrencyTransfer_CapitalTotalsUseEachSidesOwnAmount()
    {
        // Arrange
        int eurId = await CreateCapitalAsync("EUR", 1000m);
        int czkId = await CreateCapitalAsync("CZK", 0m);

        // Act
        HttpResponseMessage transfer = await Client.PostAsJsonAsync("/api/transfers", new
        {
            sourceCapitalId = eurId,
            destinationCapitalId = czkId,
            amount = 400m,
            destinationAmount = 9770m
        });
        transfer.EnsureSuccessStatusCode();

        // Assert
        CapitalResponse? eur = await Client.GetFromJsonAsync<CapitalResponse>($"/api/capitals/{eurId}");
        CapitalResponse? czk = await Client.GetFromJsonAsync<CapitalResponse>($"/api/capitals/{czkId}");

        eur!.TotalTransferOut.Should().Be(400m);
        eur.TotalTransferIn.Should().Be(0m);
        czk!.TotalTransferIn.Should().Be(9770m);
        czk.TotalTransferOut.Should().Be(0m);
    }

    [Fact]
    public async Task GetAllTransfers_ReturnsResults()
    {
        await CreateTransferAsync();

        HttpResponseMessage response = await Client.GetAsync("/api/transfers");

        response.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task DeleteTransfer_ReturnsSuccess()
    {
        int id = await CreateTransferAsync();

        HttpResponseMessage response = await Client.DeleteAsync($"/api/transfers/{id}");

        response.StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.NoContent);
    }
}
