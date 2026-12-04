using Deed.Application.Abstractions.Messaging;
using Deed.Application.BankContacts.Requests;

namespace Deed.Application.BankContacts.Commands.Create;

public sealed record CreateBankContactCommand(
    string Name,
    string Kind,
    bool IsOwn,
    IReadOnlyList<BankContactIdentifierRequest> Identifiers)
    : ICommand<int>, IBankContactInput;
