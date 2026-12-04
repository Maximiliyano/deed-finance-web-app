using System.Security.Cryptography;
using Deed.Application.Abstractions.Settings;
using Deed.Application.BankConnections.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Repositories;
using Microsoft.Extensions.Options;
using Serilog;

namespace Deed.Application.BankConnections.Service;

internal sealed class MonobankWebhookRegistrar(
    IMonobankService monobank,
    IBankConnectionRepository repository,
    IOptions<MonobankWebhookSettings> options)
    : IMonobankWebhookRegistrar
{
    private const string Route = "api/bank-webhooks/monobank";
    private const int KeyBytes = 32;

    private readonly Uri? _baseUri = ParseBaseUri(options.Value.PublicBaseUrl);

    public bool IsEnabled => _baseUri is not null;

    public TimeSpan FallbackSyncInterval => TimeSpan.FromMinutes(Math.Max(options.Value.FallbackSyncMinutes, 1));

    public async Task<bool> RegisterAsync(
        BankConnection connection,
        string token,
        CancellationToken cancellationToken)
    {
        if (_baseUri is null)
        {
            return false;
        }

        var key = connection.WebhookKey
            ?? (await repository.GetAsync(new MonobankWebhookKeySpecification(connection.CreatedBy), cancellationToken).ConfigureAwait(false))?.WebhookKey
            ?? GenerateKey();

        var url = new Uri(_baseUri, $"{Route}?key={key}");

        var result = await monobank.SetWebhookAsync(token, url, cancellationToken).ConfigureAwait(false);

        if (!result.IsSuccess)
        {
            Log.Information(
                "Monobank webhook was not registered for {User} ({Label}): {Reason}, polling stays on",
                connection.CreatedBy,
                connection.Label,
                result.Errors.FirstOrDefault()?.Code);

            return false;
        }

        connection.WebhookKey = key;

        Log.Information("Monobank webhook registered for {User} ({Label})", connection.CreatedBy, connection.Label);

        return true;
    }

    private static string GenerateKey()
        => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(KeyBytes));

    private static Uri? ParseBaseUri(string? value)
        => Uri.TryCreate(value?.Trim(), UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps
            ? new Uri(uri.GetLeftPart(UriPartial.Authority))
            : null;
}
