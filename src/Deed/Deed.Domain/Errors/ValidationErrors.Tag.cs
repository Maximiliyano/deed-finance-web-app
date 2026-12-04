using Deed.Domain.Constants;
using Deed.Domain.Results;

namespace Deed.Domain.Errors;

public static partial class ValidationErrors
{
    public static class Tag
    {
        public static Error AlreadyExists
            => Error.Conflict(nameof(AlreadyExists), "This tag was already exists.");
    }
}
