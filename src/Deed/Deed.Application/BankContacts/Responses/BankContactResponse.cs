namespace Deed.Application.BankContacts.Responses;

public sealed record BankContactResponse(
    int Id,
    string Name,
    string Kind,
    bool IsOwn,
    IReadOnlyList<BankContactIdentifierResponse> Identifiers);
