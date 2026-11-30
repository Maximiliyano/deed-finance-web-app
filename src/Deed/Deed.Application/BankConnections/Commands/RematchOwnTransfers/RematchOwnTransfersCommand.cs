using Deed.Application.Abstractions.Messaging;

namespace Deed.Application.BankConnections.Commands.RematchOwnTransfers;

public sealed record RematchOwnTransfersCommand : ICommand<int>;
