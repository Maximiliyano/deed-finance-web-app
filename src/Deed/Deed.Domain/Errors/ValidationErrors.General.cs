using Deed.Domain.Constants;
using Deed.Domain.Results;

namespace Deed.Domain.Errors;

public static partial class ValidationErrors
{
    public static class General
    {
        public static Error NotFound(string entity)
            => Error.NotFound(nameof(NotFound), $"The {entity} was not found.");

        public static Error NameAlreadyExists
            => Error.Conflict(nameof(NameAlreadyExists), "The entity name was already exists.");

        public static Error AmountMustBeGreaterThanZero
            => Error.BadRequest(nameof(AmountMustBeGreaterThanZero), "Amount must be greater than zero.");

        public static Error PaymentDateInFuture
            => Error.BadRequest(nameof(PaymentDateInFuture), "The payment date cannot be in the future.");

        public static Error InvalidCurrencyType
            => Error.BadRequest(nameof(InvalidCurrencyType), "The currency type is invalid.");

        public static Error InvalidDirection
            => Error.BadRequest(nameof(InvalidDirection), "The debt direction is invalid.");

        public static Error InvalidTheme
            => Error.BadRequest(nameof(InvalidTheme), "The theme is invalid.");

        public static Error InvalidTimeZone
            => Error.BadRequest(nameof(InvalidTimeZone), "The time zone is not recognised.");

        public static Error InvalidCronExpression
            => Error.BadRequest(nameof(InvalidCronExpression), "The schedule is not a valid cron expression, or it fires more often than once an hour.");
    }
}
