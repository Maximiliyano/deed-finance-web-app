using Deed.Application.Abstractions.Messaging;

namespace Deed.Application.BankRules.Commands.LockCategory;

public sealed record LockBankRecordCategoryCommand(
    int? ExpenseId,
    int? IncomeId,
    int CategoryId,
    string Text,
    bool ConvertPast) : ICommand<int>;
