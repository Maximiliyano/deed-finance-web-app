using Deed.Domain.Entities;

namespace Deed.Domain.Repositories;

public sealed record CapitalReferences(
    IReadOnlyList<Expense> Expenses,
    IReadOnlyList<Income> Incomes,
    IReadOnlyList<Transfer> Transfers,
    IReadOnlyList<UtilityBill> UtilityBills,
    IReadOnlyList<Debt> Debts,
    IReadOnlyList<BudgetEstimation> BudgetEstimations,
    IReadOnlyList<BankConnection> BankConnections);
