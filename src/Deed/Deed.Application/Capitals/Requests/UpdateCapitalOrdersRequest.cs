using Deed.Application.Abstractions;

namespace Deed.Application.Capitals.Requests;

public sealed record UpdateCapitalOrdersRequest(
    IEnumerable<EntityOrder> Capitals
);
