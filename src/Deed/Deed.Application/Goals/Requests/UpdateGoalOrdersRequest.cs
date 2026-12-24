using Deed.Application.Abstractions;

namespace Deed.Application.Goals.Requests;

public sealed record UpdateGoalOrdersRequest(
    IEnumerable<EntityOrder> Goals
);
