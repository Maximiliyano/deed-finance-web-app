using System.Security.Cryptography;
using System.Text;
using Deed.Application.Abstractions.Caching;
using Deed.Application.Abstractions.Settings;
using Deed.Application.BankNotifications.Import;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;
using Microsoft.Extensions.Options;
using Serilog;

namespace Deed.Application.BankNotifications.Ai;

internal sealed class AiCategorySuggestion(
    IOptions<AnthropicSettings> options,
    IUserSettingsRepository userSettingsRepository,
    ICategoryClassifier classifier,
    IBankCategorySuggester categories,
    ICacheService cache)
    : IAiCategorySuggestion
{
    private static readonly TimeSpan HitLifetime = TimeSpan.FromDays(30);
    private static readonly TimeSpan MissLifetime = TimeSpan.FromDays(1);

    private readonly Dictionary<string, bool> _optedIn = new(StringComparer.Ordinal);
    private int _calls;

    public async Task<BankCategorySuggestion?> SuggestAsync(
        BankNotification notification,
        CancellationToken cancellationToken)
    {
        var settings = options.Value;

        if (!settings.Enabled
            || string.IsNullOrWhiteSpace(settings.ApiKey)
            || notification.Kind != BankNotificationKind.Transaction
            || notification.Direction == BankTransactionDirection.None
            || notification.Type == BankTransactionType.Transfer)
        {
            return null;
        }

        var counterparty = notification.Counterparty?.Trim();

        if (string.IsNullOrEmpty(counterparty) || !await OptedInAsync(notification.CreatedBy, cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        var available = await categories.CategoriesAsync(notification.Direction, cancellationToken).ConfigureAwait(false);

        if (available.Count == 0)
        {
            return null;
        }

        var key = CacheKeys.AiCategory(Hash(notification.Direction, counterparty, notification.Mcc));
        var cached = await cache.GetAsync<string>(key, cancellationToken).ConfigureAwait(false);
        string? chosen;

        if (cached is not null)
        {
            chosen = cached.Length == 0 ? null : cached;
        }
        else
        {
            if (_calls >= settings.MaxCallsPerRequest)
            {
                return null;
            }

            _calls++;

            try
            {
                chosen = await classifier
                    .ClassifyAsync(
                        new CategoryClassificationRequest(
                            counterparty,
                            notification.Purpose,
                            notification.Mcc,
                            notification.Direction == BankTransactionDirection.Outgoing,
                            [.. available.Select(c => c.Name)]),
                        cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
            {
                Log.Warning(ex, "The AI category suggestion failed, the row stays without a suggestion");

                return null;
            }

            await cache.SetAsync(key, chosen ?? string.Empty, chosen is null ? MissLifetime : HitLifetime, cancellationToken).ConfigureAwait(false);
        }

        var category = chosen is null ? null : available.FirstOrDefault(c => string.Equals(c.Name, chosen, StringComparison.OrdinalIgnoreCase));

        return category is null ? null : new BankCategorySuggestion(category.Id, category.Name);
    }

    private async Task<bool> OptedInAsync(
        string createdBy,
        CancellationToken cancellationToken)
    {
        if (!_optedIn.TryGetValue(createdBy, out var enabled))
        {
            enabled = (await userSettingsRepository.GetAsync(createdBy, cancellationToken).ConfigureAwait(false))?.AiCategorySuggestionsEnabled == true;
            _optedIn[createdBy] = enabled;
        }

        return enabled;
    }

    private static string Hash(
        BankTransactionDirection direction,
        string counterparty,
        int? mcc)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{direction}|{counterparty.ToUpperInvariant()}|{mcc}")))[..32];
}
