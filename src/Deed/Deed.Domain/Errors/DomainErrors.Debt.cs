using Deed.Domain.Results;

namespace Deed.Domain.Errors;

public static partial class DomainErrors
{
    public static class Debt
    {
        public static Error BankLinked
            => Error.Conflict("Debt.BankLinked", "The amount of a debt created from a bank transaction can't be changed.");
    }
}
