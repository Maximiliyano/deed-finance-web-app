using Deed.Domain.Results;

namespace Deed.Domain.Errors;

public static partial class DomainErrors
{
    public static class DeletedItem
    {
        public static Error NotFound
            => Error.NotFound("DeletedItem.NotFound", "This item is not in your deleted items anymore.");

        public static Error CapitalDeleted(string name)
            => Error.Conflict("DeletedItem.CapitalDeleted", $"Restore the capital \"{name}\" first.");

        public static Error CategoryDeleted(string name)
            => Error.Conflict("DeletedItem.CategoryDeleted", $"Restore the category \"{name}\" first.");
    }
}
