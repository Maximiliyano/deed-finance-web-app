namespace Deed.Application.BankNotifications.Responses;

public sealed record BankRowInfo(
    int NotificationId,
    string Type,
    string? Counterparty,
    string? CounterpartyAccount,
    string? AccountLabel,
    decimal? BalanceAfter,
    DateTimeOffset OccurredAt,
    string ImportStatus,
    string? ReviewReason);
