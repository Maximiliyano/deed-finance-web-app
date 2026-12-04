using Deed.Application.Abstractions.Messaging;

namespace Deed.Application.TransferRequests.Commands.Accept;

public sealed record AcceptTransferRequestCommand(
    int Id,
    int CapitalId) : ICommand;
