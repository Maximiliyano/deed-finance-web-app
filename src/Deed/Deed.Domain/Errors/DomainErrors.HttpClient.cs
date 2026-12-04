using Deed.Domain.Results;

namespace Deed.Domain.Errors;

public static partial class DomainErrors
{
    public static class HttpClient
    {
        public static Error Execution
            => Error.Failure(nameof(Execution), "The http request execution was failed.");

        public static Error Serialization
            => Error.Failure(nameof(Serialization), "The content execution into exchange was failed.");

        public static Error InvalidOperation
            => Error.BadRequest(nameof(InvalidOperation), "The operation is invalid.");
    }
}
