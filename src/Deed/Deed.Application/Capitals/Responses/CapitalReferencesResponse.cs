namespace Deed.Application.Capitals.Responses;

public sealed record CapitalReferencesResponse(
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
