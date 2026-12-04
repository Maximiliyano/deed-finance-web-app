using Deed.Application.BankContacts.Requests;

namespace Deed.Application.BankContacts;

internal interface IBankContactInput
{
    string Name { get; }

    string Kind { get; }

    IReadOnlyList<BankContactIdentifierRequest> Identifiers { get; }
}
