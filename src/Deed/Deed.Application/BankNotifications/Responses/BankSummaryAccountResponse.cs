namespace Deed.Application.BankNotifications.Responses;

public sealed record BankSummaryAccountResponse(
    int? ConnectionId,
    string Label,
    decimal Income,
    decimal Expense,
    int Count);
