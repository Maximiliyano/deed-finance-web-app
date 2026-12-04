namespace Deed.Application.AdminUsers.Responses;

public sealed record AdminUsersPageResponse(
    int Total,
    int Page,
    int PageSize,
    IReadOnlyList<AdminUserResponse> Items);
