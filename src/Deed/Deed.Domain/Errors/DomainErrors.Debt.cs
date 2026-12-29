using Deed.Domain.Results;

namespace Deed.Domain.Errors;

public static partial class DomainErrors
{
    public static class Debt
    {
        public static Error BankLinked
            => Error.Conflict("Debt.BankLinked", "The amount of a debt created from a bank transaction can't be changed.");

        public static Error NotRepayable
            => Error.Conflict("Debt.NotRepayable", "This debt is already paid or goes the other way, so this payment can't repay it.");

        public static Error RepaymentExceedsRemaining
            => Error.BadRequest("Debt.RepaymentExceedsRemaining", "The payment is larger than what is left of this debt.");
    }
}
