using Deed.Application.Abstractions.Messaging;
using Deed.Application.DeletedItems.Responses;

namespace Deed.Application.DeletedItems.Commands.Restore;

public sealed record RestoreDeletedItemCommand(
    DeletedItemKind Kind,
    int Id)
    : ICommand<RestoreDeletedItemResponse>;
