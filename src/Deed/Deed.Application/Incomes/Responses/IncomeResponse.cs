using Deed.Application.BankNotifications.Responses;

namespace Deed.Application.Incomes.Responses;

public sealed record IncomeResponse(
    int Id,
    int CapitalId,
    int CategoryId,
    decimal Amount,
    DateTimeOffset PaymentDate,
    string? Purpose,
    string[] Tags,
    BankRowInfo? Bank = null);
