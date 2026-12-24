using Deed.Application.BankNotifications.Responses;
using Deed.Application.Expenses.Commands.Create;
using Deed.Application.Expenses.Responses;
using Deed.Domain.Entities;

namespace Deed.Application.Expenses;

internal static class ExpenseExtensions
{
    internal static ExpenseResponse ToResponse(
        this Expense expense,
        IReadOnlyDictionary<string, BankRowInfo>? bank = null)
        => new(
            expense.Id,
            expense.CategoryId,
            expense.CapitalId,
            expense.Amount,
            expense.PaymentDate,
            expense.Purpose,
            [.. expense.Tags.Select(t => t.Tag.Name)],
            expense.BankExternalId is { } externalId && bank is not null && bank.TryGetValue(externalId, out var info) ? info : null);

    internal static IEnumerable<ExpenseResponse> ToResponses(
        this IEnumerable<Expense> expenses,
        IReadOnlyDictionary<string, BankRowInfo>? bank = null)
        => expenses.Select(e => e.ToResponse(bank));

    internal static Expense ToEntity(this CreateExpenseCommand command)
        => new()
        {
            Amount = command.Amount,
            Purpose = command.Purpose,
            CategoryId = command.CategoryId,
            CapitalId = command.CapitalId,
            PaymentDate = command.PaymentDate
        };
}
