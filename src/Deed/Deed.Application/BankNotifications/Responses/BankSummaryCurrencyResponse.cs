namespace Deed.Application.BankNotifications.Responses;

public sealed record BankSummaryCurrencyResponse(
    string Currency,
    decimal Income,
    decimal Expense,
    decimal ExchangeIn,
    decimal ExchangeOut,
    int Count,
    IReadOnlyList<BankSummaryPeriodResponse> Periods,
    IReadOnlyList<BankSummaryTypeResponse> Types,
    IReadOnlyList<BankSummaryAccountResponse> Accounts,
    IReadOnlyList<BankSummaryCounterpartyResponse> TopIncome,
    IReadOnlyList<BankSummaryCounterpartyResponse> TopExpense);
