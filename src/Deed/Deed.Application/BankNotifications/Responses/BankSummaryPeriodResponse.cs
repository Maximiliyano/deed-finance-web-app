namespace Deed.Application.BankNotifications.Responses;

public sealed record BankSummaryPeriodResponse(
    DateOnly Start,
    decimal Income,
    decimal Expense,
    int Count);
