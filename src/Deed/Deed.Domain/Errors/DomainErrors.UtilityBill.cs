using Deed.Domain.Results;

namespace Deed.Domain.Errors;

public static partial class DomainErrors
{
    public static class UtilityBill
    {
        public static Error MeterReadingRequired
            => Error.BadRequest("UtilityBill.MeterReadingRequired", "Enter the current meter reading to pay this bill.");

        public static Error PreviousMeterReadingRequired
            => Error.BadRequest("UtilityBill.PreviousMeterReadingRequired", "There is no reading from last month. Enter the previous meter reading to calculate the consumption.");

        public static Error MeterReadingNotIncreasing
            => Error.BadRequest("UtilityBill.MeterReadingNotIncreasing", "The current meter reading must be greater than the previous one.");
    }
}
