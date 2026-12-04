using Deed.Domain.Results;

namespace Deed.Domain.Errors;

public static partial class DomainErrors
{
    public static class Acting
    {
        public static Error NotFound
            => Error.NotFound("Acting.NotFound", "This user was not found.");

        public static Error Forbidden
            => Error.Forbidden("Acting.Forbidden", "Only administrators can act on behalf of another user.");

        public static Error Invalid
            => Error.BadRequest("Acting.Invalid", "The user to act on behalf of is invalid.");
    }
}
