namespace Deed.Application.UtilityBills.Requests;

public sealed record PayUtilityBillRequest(
    decimal Amount,
    DateTimeOffset? PaymentDate,
    decimal? MeterReading = null,
    decimal? PreviousMeterReading = null);
