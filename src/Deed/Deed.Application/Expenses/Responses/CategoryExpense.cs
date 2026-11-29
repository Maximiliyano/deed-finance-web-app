namespace Deed.Application.Expenses.Responses;

public sealed record CategoryExpenseResponse(
    int CategoryId,
    string Name,
    decimal CategorySum,
    decimal Percentage,
    decimal MonthlyLimit,
    string? Icon,
    string? Color,
    IEnumerable<ExpenseResponse> Expenses
);
