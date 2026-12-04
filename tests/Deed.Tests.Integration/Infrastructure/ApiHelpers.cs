using System.Net;
using System.Net.Http.Json;
using Deed.Application.Capitals.Requests;
using Deed.Application.Capitals.Responses;
using Deed.Application.TransferRequests.Responses;

namespace Deed.Tests.Integration.Infrastructure;

internal static class ApiHelpers
{
    internal static async Task<int> CreateCapitalAsync(
        HttpClient client,
        string currency,
        decimal balance,
        string? name = null)
    {
        CreateCapitalRequest request = new(name ?? $"Cap_{Guid.NewGuid().ToString("N")[..8]}", balance, currency, true, false);

        HttpResponseMessage response = await client.PostAsJsonAsync("/api/capitals", request);

        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<int>();
    }

    internal static async Task<CapitalResponse> GetCapitalAsync(
        HttpClient client,
        int id)
    {
        CapitalResponse? capital = await client.GetFromJsonAsync<CapitalResponse>($"/api/capitals/{id}");

        return capital ?? throw new InvalidOperationException($"Capital {id} was not returned.");
    }

    internal static async Task<List<CapitalResponse>> ListCapitalsAsync(HttpClient client)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/capitals/all", new
        {
            searchTerm = (string?)null,
            sortBy = (string?)null,
            sortDirection = (string?)null,
            filterBy = (string?)null
        });

        if (response.StatusCode == HttpStatusCode.NoContent)
        {
            return [];
        }

        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<List<CapitalResponse>>() ?? [];
    }

    internal static async Task<TransferRequestsResponse> GetTransferRequestsAsync(HttpClient client)
    {
        TransferRequestsResponse? requests = await client.GetFromJsonAsync<TransferRequestsResponse>("/api/transfer-requests");

        return requests ?? throw new InvalidOperationException("Transfer requests were not returned.");
    }

    internal static async Task SaveSettingsAsync(
        HttpClient client,
        string currency = "UAH")
    {
        HttpResponseMessage response = await client.PutAsJsonAsync("/api/user-settings", new
        {
            currency,
            balanceReminderEnabled = false,
            balanceReminderCron = (string?)null,
            expenseReminderEnabled = false,
            expenseReminderCron = (string?)null,
            debtReminderEnabled = false,
            debtReminderCron = (string?)null,
            emailNotificationsEnabled = false
        });

        response.EnsureSuccessStatusCode();
    }

    internal static async Task<int> CreateBankContactAsync(
        HttpClient client,
        string name,
        string kind,
        bool isOwn,
        params (string Type, string Value)[] identifiers)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/bank-contacts", new
        {
            name,
            kind,
            isOwn,
            identifiers = identifiers.Select(i => new { type = i.Type, value = i.Value }).ToArray()
        });

        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<int>();
    }

    internal static async Task<int> SendTransferAsync(
        HttpClient client,
        string recipientUserId,
        int sourceCapitalId,
        decimal amount,
        string? note = null)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync("/api/transfer-requests", new
        {
            recipientUserId,
            sourceCapitalId,
            amount,
            note
        });

        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<int>();
    }
}
