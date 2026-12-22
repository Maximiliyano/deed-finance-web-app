namespace Deed.Domain.Repositories;

public interface IUserDirectoryRepository
{
    Task<UserDirectoryPage> GetPageAsync(
        string? search,
        string excludeUserId,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UserDirectoryEntry>> SearchByEmailAsync(
        string term,
        string excludeUserId,
        int take,
        CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(
        string userId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<string, UserDataCounts>> GetDataCountsAsync(
        IReadOnlyCollection<string> userIds,
        CancellationToken cancellationToken = default);
}
