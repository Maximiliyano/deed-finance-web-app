namespace Deed.Application.BankContacts.Requests;

public sealed record BankContactRequest(
    string Name,
    string Kind,
    bool IsOwn,
    IReadOnlyList<BankContactIdentifierRequest> Identifiers);
