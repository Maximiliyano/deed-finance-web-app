using Deed.Application.Abstractions.Messaging;
using Deed.Application.BankContacts.Responses;

namespace Deed.Application.BankContacts.Commands.Reapply;

public sealed record ReapplyBankContactsCommand(bool DryRun) : ICommand<BankContactReapplyResponse>;
