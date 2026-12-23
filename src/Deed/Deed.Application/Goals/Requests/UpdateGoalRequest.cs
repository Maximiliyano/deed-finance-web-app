namespace Deed.Application.Goals.Requests;

public sealed record UpdateGoalRequest(
    string Title,
    decimal TargetAmount,
    string Currency,
    decimal CurrentAmount,
    DateTimeOffset? Deadline,
    string? Note,
    bool IsCompleted);
