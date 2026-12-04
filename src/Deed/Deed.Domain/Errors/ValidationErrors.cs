using Deed.Domain.Constants;
using Deed.Domain.Results;

namespace Deed.Domain.Errors;

public static class ValidationErrors
{
    public static class Tag
    {
        public static Error AlreadyExists
            => Error.Conflict(nameof(AlreadyExists), "This tag was already exists.");
    }

    public static class Expense
    {
        public static Error InvalidPaymentDate
            => Error.BadRequest(nameof(InvalidPaymentDate), "The expense payment date was invalid.");

        public static Error PurposeEmptyOrWhitespace
            => Error.BadRequest("Expense.PurposeEmptyOrWhitespace", "Purpose field should not be empty or whitespace.");
    }

    public static class Capital
    {
        public static Error AlreadyExists
            => Error.Conflict(nameof(AlreadyExists), "The capital was already exists.");
    }

    public static class Category
    {
        public static Error EmptyName
            => Error.BadRequest(nameof(EmptyName), "The category name is required.");

        public static Error NameTooLong
            => Error.BadRequest(nameof(NameTooLong), $"The category name should be less than {ValidationConstants.MaxLengthName}");

        public static Error InvalidType
            => Error.BadRequest(nameof(InvalidType), "The category type is invalid.");

        public static Error AlreadyExists
            => Error.Conflict(nameof(AlreadyExists), "The category was already exists.");

        public static Error InvalidIcon
            => Error.BadRequest(nameof(InvalidIcon), "The category icon is invalid.");

        public static Error InvalidColor
            => Error.BadRequest(nameof(InvalidColor), "The category color is invalid.");
    }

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
