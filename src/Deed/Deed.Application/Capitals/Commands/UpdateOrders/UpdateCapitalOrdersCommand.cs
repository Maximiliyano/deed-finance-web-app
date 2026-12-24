using Deed.Application.Abstractions;
using Deed.Application.Abstractions.Messaging;

namespace Deed.Application.Capitals.Commands.UpdateOrders;

public sealed record UpdateCapitalOrdersCommand(
    IEnumerable<EntityOrder> Capitals)
    : ICommand;
