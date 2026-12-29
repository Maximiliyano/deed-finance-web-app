using Deed.Application.Abstractions;

namespace Deed.Application.BudgetEstimations.Requests;

public sealed record UpdateEstimationOrdersRequest(
    IEnumerable<EntityOrder> Estimations
);
