using Deed.Domain.Entities;

namespace Deed.Domain.Repositories;

public sealed record DeletedRecords(
    IReadOnlyList<Capital> Capitals,
    IReadOnlyList<Expense> Expenses,
    IReadOnlyList<Income> Incomes,
    IReadOnlyList<Transfer> Transfers,
    IReadOnlyList<Goal> Goals,
    IReadOnlyList<Debt> Debts,
    IReadOnlyList<BudgetEstimation> BudgetEstimations,
    IReadOnlyList<UtilityBill> UtilityBills);
