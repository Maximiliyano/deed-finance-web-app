using Deed.Application.Abstractions;
using Deed.Application.Abstractions.Messaging;

namespace Deed.Application.Debts.Commands.UpdateOrders;

public sealed record UpdateDebtOrdersCommand(
    IEnumerable<EntityOrder> Debts)
    : ICommand;
