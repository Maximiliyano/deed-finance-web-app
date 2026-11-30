namespace Deed.Domain.Repositories;

public sealed record UserDirectoryEntry(string UserId, string? Email);

public sealed record UserDirectoryPage(int Total, IReadOnlyList<UserDirectoryEntry> Items);

public interface IUserDirectoryRepository
{
    Task<UserDirectoryPage> GetPageAsync(string? search, int skip, int take, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UserDirectoryEntry>> SearchByEmailAsync(string term, string excludeUserId, int take, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(string userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<string, UserDataCounts>> GetDataCountsAsync(IReadOnlyCollection<string> userIds, CancellationToken cancellationToken = default);
}
