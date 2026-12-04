using Deed.Application.Abstractions.Caching;
using Deed.Application.Abstractions.Settings;
using Deed.Application.Auth;
using Deed.Application.Categories;
using Deed.Application.Categories.Response;
using Deed.Application.Categories.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;
using Microsoft.Extensions.Options;
using Serilog;

namespace Deed.Application.BankNotifications.Import;

internal sealed class BankCategorySuggester(
    ICategoryRepository repository,
    IUnitOfWork unitOfWork,
    ICacheService cache,
    IOptions<MemoryCacheSettings> settings)
    : IBankCategorySuggester
{
    private const string OtherExpenseName = "Other";
    private const string OtherIncomeName = "Other income";

    private readonly Dictionary<CategoryType, IReadOnlyList<CategoryResponse>> _loaded = [];

    public async Task<BankCategorySuggestion?> SuggestAsync(
        BankNotification notification,
        CancellationToken cancellationToken)
    {
        var categories = await CategoriesForAsync(notification, cancellationToken).ConfigureAwait(false);

        return categories is null
            ? null
            : BankCategoryResolver.Resolve(notification.Direction, notification.Mcc, notification.Counterparty, notification.Purpose, categories);
    }

    public async Task<IReadOnlyList<CategoryResponse>> CategoriesAsync(
        BankTransactionDirection direction,
        CancellationToken cancellationToken)
    {
        if (direction == BankTransactionDirection.None)
        {
            return [];
        }

        return await CategoriesOfAsync(direction == BankTransactionDirection.Outgoing ? CategoryType.Expenses : CategoryType.Incomes, cancellationToken).ConfigureAwait(false);
    }

    public async Task<BankCategorySuggestion?> FallbackAsync(
        BankNotification notification,
        CancellationToken cancellationToken)
    {
        var categories = await CategoriesForAsync(notification, cancellationToken).ConfigureAwait(false);

        if (categories is null)
        {
            return null;
        }

        return BankCategoryResolver.ResolveFallback(notification.Direction, categories)
            ?? await EnsureFallbackAsync(notification.Direction, cancellationToken).ConfigureAwait(false);
    }

    private async Task<BankCategorySuggestion> EnsureFallbackAsync(
        BankTransactionDirection direction,
        CancellationToken cancellationToken)
    {
        var type = direction == BankTransactionDirection.Outgoing ? CategoryType.Expenses : CategoryType.Incomes;

        var stored = (await repository
            .GetAllAsync(new CategoriesByQuerySpecification([], type: type, includeDeleted: false), cancellationToken)
            .ConfigureAwait(false))
            .ToResponses()
            .ToList();

        var fallback = BankCategoryResolver.ResolveFallback(direction, stored);

        if (fallback is null)
        {
            var category = new Category
            {
                Name = type == CategoryType.Expenses ? OtherExpenseName : OtherIncomeName,
                Type = type,
                CreatedBy = AuthConstants.DefaultUserName
            };

            repository.Create(category);

            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            Log.Information("Fallback bank category {Name} - {Id} was missing and has been created", category.Name, category.Id);

            fallback = new BankCategorySuggestion(category.Id, category.Name);
        }

        await cache.RemoveCategoriesAsync(cancellationToken).ConfigureAwait(false);
        _loaded.Remove(type);

        return fallback;
    }

    private async Task<IReadOnlyList<CategoryResponse>?> CategoriesForAsync(
        BankNotification notification,
        CancellationToken cancellationToken)
    {
        if (notification.Kind != BankNotificationKind.Transaction || notification.Direction == BankTransactionDirection.None)
        {
            return null;
        }

        return await CategoriesOfAsync(notification.Direction == BankTransactionDirection.Outgoing ? CategoryType.Expenses : CategoryType.Incomes, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<CategoryResponse>> CategoriesOfAsync(
        CategoryType type,
        CancellationToken cancellationToken)
    {
        if (!_loaded.TryGetValue(type, out var categories))
        {
            categories = await LoadAsync(type, cancellationToken).ConfigureAwait(false);
            _loaded[type] = categories;
        }

        return categories;
    }

    private async Task<IReadOnlyList<CategoryResponse>> LoadAsync(
        CategoryType type,
        CancellationToken cancellationToken)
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
