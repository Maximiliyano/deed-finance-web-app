namespace Deed.Domain.Repositories;

public sealed record UserDataCounts(
    int Capitals,
    int Expenses,
    int Incomes,
    int Transfers,
    int Goals,
    int Debts,
    int UtilityBills,
    int BankConnections,
    int Devices)
{
    public static readonly UserDataCounts Empty = new(0, 0, 0, 0, 0, 0, 0, 0, 0);
}
