namespace Deed.Application.Dashboard.Responses;

public sealed record DashboardMonthResponse(
    int Year,
    int Month,
    decimal Income,
    decimal Expense,
    IReadOnlyList<CategoryAmountResponse> IncomesByCategory,
    IReadOnlyList<CategoryAmountResponse> ExpensesByCategory);
