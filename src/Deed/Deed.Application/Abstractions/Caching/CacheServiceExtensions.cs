namespace Deed.Application.Abstractions.Caching;

public static class CacheServiceExtensions
{
    public static Task RemoveCategoriesAsync(
        this ICacheService cache,
        CancellationToken ct = default) =>
        Task.WhenAll(CacheKeys.AllCategoryKeys().Select(key => cache.RemoveAsync(key, ct)));

    public static async Task<T> GetOrCreateAsync<T>(
        this ICacheService cache,
        string key,
        TimeSpan expiration,
        Func<Task<T>> factory,
        CancellationToken ct = default)
        where T : class
    {
        var cached = await cache.GetAsync<T>(key, ct).ConfigureAwait(false);

        if (cached is not null)
        {
            return cached;
        }

        var value = await factory().ConfigureAwait(false);

        await cache.SetAsync(key, value, expiration, ct).ConfigureAwait(false);

        return value;
    }
}
