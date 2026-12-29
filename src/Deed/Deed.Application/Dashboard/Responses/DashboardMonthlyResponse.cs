namespace Deed.Application.Dashboard.Responses;

public sealed record DashboardMonthlyResponse(
    string Currency,
    IReadOnlyList<DashboardMonthResponse> Months);
