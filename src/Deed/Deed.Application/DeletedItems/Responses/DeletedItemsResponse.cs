namespace Deed.Application.DeletedItems.Responses;

public sealed record DeletedItemsResponse(
    int RetentionMonths,
    IReadOnlyList<DeletedItemResponse> Items);
