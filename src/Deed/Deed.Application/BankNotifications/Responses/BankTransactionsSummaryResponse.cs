namespace Deed.Application.BankNotifications.Responses;

public sealed record BankTransactionsSummaryResponse(
    string Period,
    DateTimeOffset From,
    DateTimeOffset To,
    IReadOnlyList<BankSummaryCurrencyResponse> Currencies);
