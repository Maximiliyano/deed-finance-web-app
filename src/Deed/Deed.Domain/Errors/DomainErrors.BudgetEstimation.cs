using Deed.Domain.Results;

namespace Deed.Domain.Errors;

public static partial class DomainErrors
{
    public static class BudgetEstimation
    {
        public static Error CompletedAndCancelled
            => Error.BadRequest("BudgetEstimation.CompletedAndCancelled", "An estimation cannot be completed and marked as not going to be completed at the same time.");
    }
}
