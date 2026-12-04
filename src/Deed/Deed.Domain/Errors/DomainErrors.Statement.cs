using Deed.Domain.Results;

namespace Deed.Domain.Errors;

public static partial class DomainErrors
{
    public static class Statement
    {
        public static Error Unreadable
            => Error.BadRequest("Statement.Unreadable", "This file is not a readable XLSX statement.");

        public static Error TooLarge
            => Error.BadRequest("Statement.TooLarge", "The statement file is too large.");

        public static Error NoTransactions
            => Error.BadRequest("Statement.NoTransactions", "No transaction table was found in this statement.");

        public static Error TooManyRows
            => Error.BadRequest("Statement.TooManyRows", "The statement has too many transactions to import at once.");

        public static Error UnknownCurrency
            => Error.BadRequest("Statement.UnknownCurrency", "The currency of this card is not supported, so a capital cannot be created for it.");

        public static Error InvalidTargets
            => Error.BadRequest("Statement.InvalidTargets", "The chosen accounts for the cards are not valid.");

        public static Error ClosingBalanceMissing
            => Error.BadRequest("Statement.ClosingBalanceMissing", "The closing balance could not be read from this statement.");
    }
}
