namespace Deed.Application.BankContacts.Requests;

public sealed record BankContactIdentifierRequest(
    string Type,
    string Value);
