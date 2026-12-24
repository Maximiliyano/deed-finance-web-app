using Deed.Application.Abstractions.Caching;
using Deed.Application.Abstractions.Settings;
using Deed.Application.Auth;
using Deed.Application.Categories;
using Deed.Application.Categories.Response;
using Deed.Application.Categories.Specifications;
using Deed.Domain.Constants;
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
    private const string OtherIcon = "fa-ellipsis";
    private const string OtherColor = "#78716C";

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

        return await CategoriesOfAsync(direction.ToCategoryType(), cancellationToken).ConfigureAwait(false);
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
        var type = direction.ToCategoryType();
        var stored = await ReadAsync(type, cancellationToken).ConfigureAwait(false);

        var fallback = BankCategoryResolver.ResolveFallback(direction, stored);

        if (fallback is null)
        {
            var category = new Category
            {
                Name = type == CategoryType.Expenses ? OtherExpenseName : OtherIncomeName,
                Type = type,
                Icon = OtherIcon,
                Color = OtherColor,
                CreatedBy = SystemUser.Name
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

        return await CategoriesOfAsync(notification.Direction.ToCategoryType(), cancellationToken).ConfigureAwait(false);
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

    private async Task<List<CategoryResponse>> ReadAsync(
        CategoryType type,
        CancellationToken cancellationToken)
        => (await repository
            .GetAllAsync(new CategoriesByQuerySpecification([], type: type, includeDeleted: false), cancellationToken)
            .ConfigureAwait(false))
            .ToResponses()
            .ToList();

    private async Task<IReadOnlyList<CategoryResponse>> LoadAsync(
        CategoryType type,
        CancellationToken cancellationToken)
    {
        return await cache
            .GetOrCreateAsync(
                CacheKeys.Category(type, false),
                TimeSpan.FromHours(settings.Value.CategoriesTimespanInHours),
                () => ReadAsync(type, cancellationToken),
                cancellationToken)
            .ConfigureAwait(false);
    }
}
