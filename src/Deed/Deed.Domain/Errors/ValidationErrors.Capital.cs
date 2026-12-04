using Deed.Domain.Constants;
using Deed.Domain.Results;

namespace Deed.Domain.Errors;

public static partial class ValidationErrors
{
    public static class Capital
    {
        public static Error AlreadyExists
            => Error.Conflict(nameof(AlreadyExists), "The capital was already exists.");
    }
}
