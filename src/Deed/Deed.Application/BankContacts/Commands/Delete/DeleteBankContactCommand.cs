using Deed.Application.Abstractions.Messaging;

namespace Deed.Application.BankContacts.Commands.Delete;

public sealed record DeleteBankContactCommand(int Id) : ICommand;
