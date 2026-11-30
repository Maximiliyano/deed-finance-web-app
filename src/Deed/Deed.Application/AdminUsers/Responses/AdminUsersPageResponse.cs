namespace Deed.Application.AdminUsers.Responses;

public sealed record AdminUserResponse(
    string UserId,
    string? Email,
    AdminUserCountsResponse Counts);

public sealed record AdminUserCountsResponse(
    int Capitals,
    int Expenses,
    int Incomes,
    int Transfers,
    int Goals,
    int Debts,
    int UtilityBills,
    int BankConnections,
    int Devices);

public sealed record AdminUsersPageResponse(
    int Total,
    int Page,
    int PageSize,
    IReadOnlyList<AdminUserResponse> Items);
