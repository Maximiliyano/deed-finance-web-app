namespace Deed.Application.BankRules.Requests;

public sealed record LockBankRecordCategoryRequest(
    int? ExpenseId,
    int? IncomeId,
    int CategoryId,
    string Text,
    bool ConvertPast = false);
