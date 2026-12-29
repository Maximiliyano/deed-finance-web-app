using Deed.Domain.Results;

namespace Deed.Domain.Errors;

public static partial class DomainErrors
{
    public static class Capital
    {
        public static Error ForSavingsOnly
            => Error.BadRequest("Capital.ForSavingsOnly", "Capital is only for savings.");

        public static Error ReferenceExists
            => Error.Conflict("Capital.ReferenceExists", "Capital cannot be deleted because it has related references.");

        public static Error Managed
            => Error.BadRequest("Capital.Managed", "This capital is managed by a bank connection and cannot be changed manually.");

        public static Error BankRowLocked
            => Error.BadRequest("Capital.BankRowLocked", "A transaction that came from the bank cannot be moved to another capital.");
    }
}
