using Deed.Application.Abstractions;
using Deed.Application.Abstractions.Messaging;

namespace Deed.Application.Goals.Commands.UpdateOrders;

public sealed record UpdateGoalOrdersCommand(
    IEnumerable<EntityOrder> Goals)
    : ICommand;
