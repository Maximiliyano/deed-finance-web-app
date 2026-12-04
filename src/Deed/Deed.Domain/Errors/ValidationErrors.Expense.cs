using Deed.Domain.Constants;
using Deed.Domain.Results;

namespace Deed.Domain.Errors;

public static partial class ValidationErrors
{
    public static class Expense
    {
        public static Error InvalidPaymentDate
            => Error.BadRequest(nameof(InvalidPaymentDate), "The expense payment date was invalid.");

        public static Error PurposeEmptyOrWhitespace
            => Error.BadRequest("Expense.PurposeEmptyOrWhitespace", "Purpose field should not be empty or whitespace.");
    }
}
