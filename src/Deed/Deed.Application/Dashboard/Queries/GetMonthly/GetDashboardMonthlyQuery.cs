using Deed.Application.Abstractions.Messaging;
using Deed.Application.Dashboard.Responses;

namespace Deed.Application.Dashboard.Queries.GetMonthly;

public sealed record GetDashboardMonthlyQuery(
    DateTime PeriodStart,
    DateTime PeriodEnd,
    string? Currency = null,
    IReadOnlyList<int>? CapitalIds = null)
    : IQuery<DashboardMonthlyResponse>;
