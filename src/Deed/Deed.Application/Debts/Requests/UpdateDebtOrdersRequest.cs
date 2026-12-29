using Deed.Application.Abstractions;

namespace Deed.Application.Debts.Requests;

public sealed record UpdateDebtOrdersRequest(
    IEnumerable<EntityOrder> Debts
);
