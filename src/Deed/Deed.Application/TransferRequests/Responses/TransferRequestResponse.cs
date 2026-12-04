namespace Deed.Application.TransferRequests.Responses;

public sealed record TransferRequestResponse(
    int Id,
    string? Counterparty,
    decimal Amount,
    string Currency,
    string? Note,
    int? SourceCapitalId,
    DateTimeOffset CreatedAt);
