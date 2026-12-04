namespace Deed.Application.BankNotifications.Responses;

public sealed record BankSummaryCounterpartyResponse(
    string? Name,
    decimal Amount,
    int Count);
