using Deed.Application.Abstractions.Messaging;

namespace Deed.Application.BankConnections.Commands.SyncPrivatMail;

public sealed record SyncPrivatMailCommand : ICommand<int>;
