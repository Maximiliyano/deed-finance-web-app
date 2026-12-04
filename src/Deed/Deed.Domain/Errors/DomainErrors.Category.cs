using Deed.Domain.Results;

namespace Deed.Domain.Errors;

public static partial class DomainErrors
{
    public static class Category
    {
        public static Error MonthlyLimitGreaterEqualZero
            => Error.BadRequest(nameof(MonthlyLimitGreaterEqualZero), "Monthly limit should be greater or equal zero.");

        public static Error ReferenceExists
            => Error.Conflict("Category.ReferenceExists", "Category cannot be deleted because it has related references.");
    }
}
