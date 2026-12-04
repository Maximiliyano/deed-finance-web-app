using Deed.Domain.Results;

namespace Deed.Domain.Errors;

public static partial class DomainErrors
{
    public static class Anonymous
    {
        public static Error LimitReached
            => Error.BadRequest("Anonymous.LimitReached", "Anonymous users can create up to 3 items per entity. Sign in to remove this limit.");
    }
}
