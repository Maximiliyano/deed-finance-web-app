using Deed.Application.Abstractions;
using Deed.Application.Abstractions.Messaging;

namespace Deed.Application.BudgetEstimations.Commands.UpdateOrders;

public sealed record UpdateEstimationOrdersCommand(
    IEnumerable<EntityOrder> Estimations)
    : ICommand;
