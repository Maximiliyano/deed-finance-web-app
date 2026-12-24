using Deed.Domain.Results;

namespace Deed.Domain.Errors;

public static partial class DomainErrors
{
    public static class General
    {
        public static Error Exception
            => Error.Failure(nameof(Exception), "An unexpected error occurred.");

        public static Error InvalidRequest
            => Error.BadRequest(nameof(InvalidRequest), "The request could not be read. Check the field names and value types.");

        public static Error NotFound(string name)
            => Error.NotFound(nameof(NotFound), $"The specified {name} was not found.");

        public static Error ConcurrencyConflict
            => Error.Conflict(nameof(ConcurrencyConflict), "The data was changed by another request. Reload and try again.");

        public static Error DuplicateEntry
            => Error.Conflict(nameof(DuplicateEntry), "An entry with the same unique value already exists.");

        public static Error UpdateFailed
            => Error.Failure(nameof(UpdateFailed), "Update entity failed.");

        public static Error EmptyCollection
            => Error.BadRequest(nameof(EmptyCollection), "The collection of entities is empty.");
        
        public static Error InvalidCurrency
            => Error.BadRequest(nameof(InvalidCurrency), "The currency is invalid.");

        public static Error TooManyRequests
            => Error.TooManyRequests(nameof(TooManyRequests), "Too many requests. Please wait a moment and try again.");
    }
}
