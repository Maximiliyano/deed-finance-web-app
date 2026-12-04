namespace Deed.Domain.Repositories;

public sealed record UserDirectoryPage(
    int Total,
    IReadOnlyList<UserDirectoryEntry> Items);
