namespace Deed.Application.BankContacts.Responses;

public sealed record BankContactReapplyItemResponse(
    string Kind,
    string Outcome,
    int NotificationId,
    int? OtherNotificationId,
    string Title,
    string? Detail,
    decimal Amount,
    string? Currency,
    DateTimeOffset OccurredAt,
    string? Reason);
