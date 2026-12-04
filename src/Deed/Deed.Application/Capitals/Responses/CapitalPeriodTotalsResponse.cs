namespace Deed.Application.Capitals.Responses;

public sealed record CapitalPeriodTotalsResponse(
    int CapitalId,
    decimal Income,
    decimal Expense,
    decimal TransferIn,
    decimal TransferOut
);
