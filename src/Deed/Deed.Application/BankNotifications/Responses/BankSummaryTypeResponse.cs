namespace Deed.Application.BankNotifications.Responses;

public sealed record BankSummaryTypeResponse(
    string Direction,
    string Type,
    decimal Amount,
    int Count);
