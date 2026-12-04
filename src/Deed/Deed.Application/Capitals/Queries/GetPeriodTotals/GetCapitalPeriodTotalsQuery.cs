using Deed.Application.Abstractions.Messaging;
using Deed.Application.Capitals.Responses;

namespace Deed.Application.Capitals.Queries.GetPeriodTotals;

public sealed record GetCapitalPeriodTotalsQuery(
    DateTime? PeriodStart = null,
    DateTime? PeriodEnd = null)
    : IQuery<IEnumerable<CapitalPeriodTotalsResponse>>;
