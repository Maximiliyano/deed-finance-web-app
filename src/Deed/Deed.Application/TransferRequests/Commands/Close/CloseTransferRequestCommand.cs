using Deed.Application.Abstractions.Messaging;

namespace Deed.Application.TransferRequests.Commands.Close;

public sealed record CloseTransferRequestCommand(
    int Id,
    bool ByRecipient) : ICommand;
