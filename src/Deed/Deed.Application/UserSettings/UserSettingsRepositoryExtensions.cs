using Deed.Domain.Enums;
using Deed.Domain.Repositories;

namespace Deed.Application.UserSettings;

internal static class UserSettingsRepositoryExtensions
{
    internal static async Task<CurrencyType> GetCurrencyAsync(
        this IUserSettingsRepository repository,
        string userId,
        CancellationToken cancellationToken)
    {
        var settings = await repository.GetAsync(userId, cancellationToken).ConfigureAwait(false);

        return settings.ResolveCurrency();
    }

    internal static async Task<TimeZoneInfo> GetTimeZoneAsync(
        this IUserSettingsRepository repository,
        string userId,
        CancellationToken cancellationToken)
    {
        var settings = await repository.GetAsync(userId, cancellationToken).ConfigureAwait(false);

        return UserTimeZone.Resolve(settings?.TimeZoneId);
    }
}
