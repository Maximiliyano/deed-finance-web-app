namespace Deed.Application.DeletedItems.Responses;

public sealed record DeletedItemsResponse(
    int RetentionMonths,
    IReadOnlyList<DeletedItemResponse> Items);

public sealed record DeletedItemResponse(
    string Kind,
    int Id,
    string Title,
    string? Details,
    decimal? Amount,
    string? Currency,
    string? Direction,
    DateTimeOffset DeletedAt,
    DateTimeOffset ExpiresAt,
    string? RestoreBlockedReason);

public sealed record RestoreDeletedItemResponse(int Restored);
