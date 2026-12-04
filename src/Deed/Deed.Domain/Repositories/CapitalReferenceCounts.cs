
namespace Deed.Domain.Repositories;

public sealed record CapitalReferenceCounts(
    int Expenses,
    int Incomes,
    int Transfers,
    int UtilityBills,
    int Debts,
    int BudgetEstimations,
    int BankConnections)
{
    public int Total => Expenses + Incomes + Transfers + UtilityBills + Debts + BudgetEstimations + BankConnections;
}
