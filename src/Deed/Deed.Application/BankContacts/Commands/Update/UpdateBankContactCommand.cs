using Deed.Application.Abstractions.Messaging;
using Deed.Application.BankContacts.Requests;

namespace Deed.Application.BankContacts.Commands.Update;

public sealed record UpdateBankContactCommand(
    int Id,
    string Name,
    string Kind,
    IReadOnlyList<BankContactIdentifierRequest> Identifiers)
    : ICommand, IBankContactInput;
