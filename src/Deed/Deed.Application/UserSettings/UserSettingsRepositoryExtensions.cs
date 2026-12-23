using Deed.Domain.Enums;
using Deed.Domain.Repositories;

namespace Deed.Application.UserSettings;

internal static class UserSettingsRepositoryExtensions
{
    internal const CurrencyType DefaultCurrency = CurrencyType.UAH;

    internal static async Task<CurrencyType> GetCurrencyAsync(
        this IUserSettingsRepository repository,
        string userId,
        CancellationToken cancellationToken)
    {
        var settings = await repository.GetAsync(userId, cancellationToken).ConfigureAwait(false);

        return settings is null || settings.Currency == CurrencyType.None ? DefaultCurrency : settings.Currency;
    }
}
