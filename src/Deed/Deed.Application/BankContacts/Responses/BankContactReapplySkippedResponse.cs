namespace Deed.Application.BankContacts.Responses;

public sealed record BankContactReapplySkippedResponse(
    int YourChoice,
    int ExcludedConnection,
    int AlreadyConverted,
    int NoMatch);
