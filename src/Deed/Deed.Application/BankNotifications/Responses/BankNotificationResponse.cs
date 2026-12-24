namespace Deed.Application.BankNotifications.Responses;

public sealed record BankNotificationResponse(
    int Id,
    string Kind,
    string Type,
    string Direction,
    decimal Amount,
    string? Currency,
    string? Counterparty,
    string? Purpose,
    string? AccountLabel,
    DateTimeOffset OccurredAt,
    bool IsRead,
    string ImportStatus,
    int? BankConnectionId,
    int? Mcc = null,
    decimal? BalanceAfter = null,
    int? SuggestedCategoryId = null,
    string? SuggestedCategoryName = null,
    DateTimeOffset? HeldUntil = null,
    string? CounterpartyAccount = null,
    string? ReviewReason = null);
