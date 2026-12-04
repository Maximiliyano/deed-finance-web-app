using Deed.Domain.Results;

namespace Deed.Domain.Errors;

public static partial class DomainErrors
{
    public static class Bank
    {
        public static Error TokenInvalid
            => Error.BadRequest("Bank.TokenInvalid", "The bank token is invalid or has expired.");

        public static Error NotConnected
            => Error.NotFound("Bank.NotConnected", "No bank account is connected.");

        public static Error RateLimited
            => Error.BadRequest("Bank.RateLimited", "The bank allows one request per minute. Try again shortly.");

        public static Error NotConvertible
            => Error.Conflict("Bank.NotConvertible", "This transaction is already a transfer, or its record was deleted.");

        public static Error OtherAmountRequired
            => Error.BadRequest("Bank.OtherAmountRequired", "Enter the amount on the other account.");

        public static Error RuleNeedsCounterparty
            => Error.BadRequest("Bank.RuleNeedsCounterparty", "This transaction has no name to build a rule from.");

        public static Error WebhookUnknown
            => Error.NotFound("Bank.WebhookUnknown", "No bank connection uses this webhook address.");

        public static Error CapitalNotLinked
            => Error.BadRequest("Bank.CapitalNotLinked", "Link a capital to this bank account first.");

        public static Error CurrencyMismatch
            => Error.BadRequest("Bank.CurrencyMismatch", "The transaction currency differs from the linked capital currency.");

        public static Error CategoryRequired
            => Error.BadRequest("Bank.CategoryRequired", "Choose a category for this transaction.");

        public static Error CategoryTypeMismatch
            => Error.BadRequest("Bank.CategoryTypeMismatch", "The category does not match the transaction direction.");

        public static Error InvalidPeriod
            => Error.BadRequest("Bank.InvalidPeriod", "The start of the period must be before its end.");

        public static Error AccountNotFound
            => Error.NotFound("Bank.AccountNotFound", "This bank account was not found. Refresh your accounts and try again.");

        public static Error AccountAlreadyConnected
            => Error.Conflict("Bank.AccountAlreadyConnected", "This bank account is already connected.");

        public static Error NotPending
            => Error.Conflict("Bank.NotPending", "This transaction is no longer waiting for confirmation.");

        public static Error MailNotConfigured
            => Error.BadRequest("Bank.MailNotConfigured", "Importing statements by e-mail is not set up on this server.");

        public static Error MailNotConnected
            => Error.NotFound("Bank.MailNotConnected", "Connect a Privat24 e-mail account first.");

        public static Error MailSyncFailed
            => Error.Failure("Bank.MailSyncFailed", "The statement mailbox could not be checked. Try again later.");

        public static Error WaitingForPair
            => Error.Conflict("Bank.WaitingForPair", "This transaction looks like a move between your own accounts and waits for the other side.");

        public static Error PairAmbiguous
            => Error.Conflict("Bank.PairAmbiguous", "Several transactions on your other accounts could be the other side of this transfer, choose how to record it.");

        public static Error ContactNeedsChoice
            => Error.Conflict("Bank.ContactNeedsChoice", "This person has no default action, choose how to record the transaction.");

        public static Error RepaymentUnclear
            => Error.Conflict("Bank.RepaymentUnclear", "An open debt with this person exists but the payment does not match it exactly.");

        public static Error CapitalAlreadyGenerated
            => Error.Conflict("Bank.CapitalAlreadyGenerated", "A capital is already managed for this bank account.");

        public static Error CapitalCurrencyUnknown
            => Error.BadRequest("Bank.CapitalCurrencyUnknown", "The currency of this bank account is not supported, so a capital cannot be created automatically.");
    }
}
