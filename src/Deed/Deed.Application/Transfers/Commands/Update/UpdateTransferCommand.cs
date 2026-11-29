using Deed.Application.Abstractions.Messaging;

namespace Deed.Application.Transfers.Commands.Update;

public sealed record UpdateTransferCommand(
    int Id,
    int SourceCapitalId,
    int DestinationCapitalId,
    decimal Amount,
    decimal DestinationAmount)
    : ICommand;
