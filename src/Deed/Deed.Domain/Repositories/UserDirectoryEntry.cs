namespace Deed.Domain.Repositories;

public sealed record UserDirectoryEntry(
    string UserId,
    string? Email);
