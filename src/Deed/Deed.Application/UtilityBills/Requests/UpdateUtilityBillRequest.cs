namespace Deed.Application.UtilityBills.Requests;

public sealed record UpdateUtilityBillRequest(
    string Name,
    decimal EstimatedAmount,
    string Currency,
    int DueDayOfMonth,
    int CapitalId,
    int CategoryId,
    bool IsActive,
    decimal? UnitPrice = null,
    string? Unit = null);
