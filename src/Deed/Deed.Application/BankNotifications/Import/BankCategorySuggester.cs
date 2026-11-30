using Deed.Application.Abstractions.Caching;
using Deed.Application.Abstractions.Settings;
using Deed.Application.Categories;
using Deed.Application.Categories.Response;
using Deed.Application.Categories.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;
using Microsoft.Extensions.Options;

namespace Deed.Application.BankNotifications.Import;

internal sealed class BankCategorySuggester(
    ICategoryRepository repository,
    ICacheService cache,
    IOptions<MemoryCacheSettings> settings)
    : IBankCategorySuggester
{
    private readonly Dictionary<CategoryType, IReadOnlyList<CategoryResponse>> _loaded = [];

    public async Task<BankCategorySuggestion?> SuggestAsync(BankNotification notification, CancellationToken cancellationToken)
    {
        var categories = await CategoriesForAsync(notification, cancellationToken).ConfigureAwait(false);

        return categories is null
            ? null
            : BankCategoryResolver.Resolve(notification.Direction, notification.Mcc, notification.Counterparty, notification.Purpose, categories);
    }

    public async Task<BankCategorySuggestion?> FallbackAsync(BankNotification notification, CancellationToken cancellationToken)
    {
        var categories = await CategoriesForAsync(notification, cancellationToken).ConfigureAwait(false);

        return categories is null ? null : BankCategoryResolver.ResolveFallback(notification.Direction, categories);
    }

    private async Task<IReadOnlyList<CategoryResponse>?> CategoriesForAsync(BankNotification notification, CancellationToken cancellationToken)
    {
        if (notification.Kind != BankNotificationKind.Transaction || notification.Direction == BankTransactionDirection.None)
        {
            return null;
        }

        var type = notification.Direction == BankTransactionDirection.Outgoing ? CategoryType.Expenses : CategoryType.Incomes;

        if (!_loaded.TryGetValue(type, out var categories))
        {
            categories = await LoadAsync(type, cancellationToken).ConfigureAwait(false);
            _loaded[type] = categories;
        }

        return categories;
    }

    private async Task<IReadOnlyList<CategoryResponse>> LoadAsync(CategoryType type, CancellationToken cancellationToken)
    {
        var cacheKey = CacheKeys.Category(type, false);

        var cached = await cache.GetAsync<List<CategoryResponse>>(cacheKey, cancellationToken).ConfigureAwait(false);

        if (cached is not null)
        {
            return cached;
        }

        var categories = (await repository
            .GetAllAsync(new CategoriesByQuerySpecification([], type: type, includeDeleted: false), cancellationToken)
            .ConfigureAwait(false))
            .ToResponses()
            .ToList();

        await cache.SetAsync(cacheKey, categories, TimeSpan.FromHours(settings.Value.CategoriesTimespanInHours), cancellationToken).ConfigureAwait(false);

        return categories;
    }
}
