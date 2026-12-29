using Deed.Application.BankNotifications.Responses;

namespace Deed.Application.Expenses.Responses;

public sealed record ExpenseResponse(
    int Id,
    int CategoryId,
    int CapitalId,
    decimal Amount,
    DateTimeOffset PaymentDate,
    string? Purpose,
    List<string> TagNames,
    BankRowInfo? Bank = null);
