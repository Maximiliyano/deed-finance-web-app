using Deed.Application.Abstractions.Messaging;

namespace Deed.Application.TransferRequests.Commands.Create;

public sealed record CreateTransferRequestCommand(
    string RecipientUserId,
    int SourceCapitalId,
    decimal Amount,
    string? Note)
    : ICommand<int>;
