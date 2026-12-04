namespace Deed.Application.AdminUsers.Responses;

public sealed record AdminUserResponse(
    string UserId,
    string? Email,
    AdminUserCountsResponse Counts);
