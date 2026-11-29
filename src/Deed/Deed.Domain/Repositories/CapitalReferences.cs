using Deed.Domain.Entities;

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

public sealed record CapitalReferences(
    IReadOnlyList<Expense> Expenses,
    IReadOnlyList<Income> Incomes,
    IReadOnlyList<Transfer> Transfers,
    IReadOnlyList<UtilityBill> UtilityBills,
    IReadOnlyList<Debt> Debts,
    IReadOnlyList<BudgetEstimation> BudgetEstimations,
    IReadOnlyList<BankConnection> BankConnections);
