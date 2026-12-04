namespace Deed.Domain.Repositories;

public sealed record CapitalPeriodTotals(
    int CapitalId,
    decimal Income,
    decimal Expense,
    decimal TransferIn,
    decimal TransferOut);
