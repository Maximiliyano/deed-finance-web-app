namespace Deed.Application.AdminUsers.Responses;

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
