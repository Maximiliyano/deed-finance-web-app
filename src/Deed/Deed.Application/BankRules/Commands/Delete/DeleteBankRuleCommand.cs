using Deed.Application.Abstractions.Messaging;

namespace Deed.Application.BankRules.Commands.Delete;

public sealed record DeleteBankRuleCommand(int Id) : ICommand;
