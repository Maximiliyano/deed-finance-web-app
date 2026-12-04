using Deed.Domain.Results;

namespace Deed.Domain.Errors;

public static class DomainErrors
{
    public static class General
    {
        public static Error Exception
            => Error.Failure(nameof(Exception), "An unexpected error occurred.");

        public static Error NotFound(string name)
            => Error.NotFound(nameof(NotFound), $"The specified {name} was not found.");

        public static Error ConcurrencyConflict
            => Error.Conflict(nameof(ConcurrencyConflict), "The data was changed by another request. Reload and try again.");

        public static Error UpdateFailed
            => Error.Failure(nameof(UpdateFailed), "Update entity failed.");

        public static Error EmptyCollection
            => Error.BadRequest(nameof(EmptyCollection), "The collection of entities is empty.");
        
        public static Error InvalidCurrency
            => Error.BadRequest(nameof(InvalidCurrency), "The currency is invalid.");

        public static Error TooManyRequests
            => Error.TooManyRequests(nameof(TooManyRequests), "Too many requests. Please wait a moment and try again.");
    }

    public static class Capital
    {
        public static Error ForSavingsOnly
            => Error.BadRequest(nameof(ForSavingsOnly), "Capital is only for savings.");

        public static Error ReferenceExists
            => Error.Conflict("Capital.ReferenceExists", "Capital cannot be deleted because it has related references.");

        public static Error Managed
            => Error.BadRequest("Capital.Managed", "This capital is managed by a bank connection and cannot be changed manually.");
    }

    public static class HttpClient
    {
        public static Error Execution
            => Error.Failure(nameof(Execution), "The http request execution was failed.");

        public static Error Serialization
            => Error.Failure(nameof(Serialization), "The content execution into exchange was failed.");

        public static Error InvalidOperation
            => Error.BadRequest(nameof(InvalidOperation), "The operation is invalid.");
    }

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

        public static Error CapitalAlreadyGenerated
            => Error.Conflict("Bank.CapitalAlreadyGenerated", "A capital is already managed for this bank account.");

        public static Error CapitalCurrencyUnknown
            => Error.BadRequest("Bank.CapitalCurrencyUnknown", "The currency of this bank account is not supported, so a capital cannot be created automatically.");
    }

    public static class Exchange
    {
        public static Error RateNotFound
            => Error.BadRequest("Exchange.RateNotFound", "No exchange rate is available to convert between these currencies.");
    }

    public static class UtilityBill
    {
        public static Error MeterReadingRequired
            => Error.BadRequest("UtilityBill.MeterReadingRequired", "Enter the current meter reading to pay this bill.");

        public static Error PreviousMeterReadingRequired
            => Error.BadRequest("UtilityBill.PreviousMeterReadingRequired", "There is no reading from last month. Enter the previous meter reading to calculate the consumption.");

        public static Error MeterReadingNotIncreasing
            => Error.BadRequest("UtilityBill.MeterReadingNotIncreasing", "The current meter reading must be greater than the previous one.");
    }

    public static class Debt
    {
        public static Error BankLinked
            => Error.Conflict("Debt.BankLinked", "The amount of a debt created from a bank transaction can't be changed.");
    }

    public static class Statement
    {
        public static Error Unreadable
            => Error.BadRequest("Statement.Unreadable", "This file is not a readable PDF statement.");

        public static Error TooLarge
            => Error.BadRequest("Statement.TooLarge", "The statement file is too large.");

        public static Error NoTransactions
            => Error.BadRequest("Statement.NoTransactions", "No transaction table was found in this statement.");

        public static Error TooManyRows
            => Error.BadRequest("Statement.TooManyRows", "The statement has too many transactions to import at once.");

        public static Error ClosingBalanceMissing
            => Error.BadRequest("Statement.ClosingBalanceMissing", "The closing balance could not be read from this statement.");
    }

    public static class Category
    {
        public static Error MonthlyLimitGreaterEqualZero
            => Error.BadRequest(nameof(MonthlyLimitGreaterEqualZero), "Monthly limit should be greater or equal zero.");

        public static Error ReferenceExists
            => Error.Conflict("Category.ReferenceExists", "Category cannot be deleted because it has related references.");
    }

    public static class BudgetEstimation
    {
        public static Error CompletedAndCancelled
            => Error.BadRequest("BudgetEstimation.CompletedAndCancelled", "An estimation cannot be completed and marked as not going to be completed at the same time.");
    }

    public static class UserDevice
    {
        public static Error NotFound
            => Error.NotFound("UserDevice.NotFound", "This device was not found.");

        public static Error CurrentDevice
            => Error.BadRequest("UserDevice.CurrentDevice", "The device you are using now cannot be removed.");
    }

    public static class TransferRequest
    {
        public static Error NotFound
            => Error.NotFound("TransferRequest.NotFound", "This transfer request was not found or is no longer pending.");

        public static Error RecipientNotFound
            => Error.NotFound("TransferRequest.RecipientNotFound", "The recipient was not found.");

        public static Error SelfRecipient
            => Error.BadRequest("TransferRequest.SelfRecipient", "Choose another person. To move money between your own capitals use a regular transfer.");

        public static Error CurrencyMismatch
            => Error.BadRequest("TransferRequest.CurrencyMismatch", "Choose a capital in the same currency as the transfer.");
    }

    public static class Acting
    {
        public static Error NotFound
            => Error.NotFound("Acting.NotFound", "This user was not found.");

        public static Error Forbidden
            => Error.Forbidden("Acting.Forbidden", "Only administrators can act on behalf of another user.");

        public static Error Invalid
            => Error.BadRequest("Acting.Invalid", "The user to act on behalf of is invalid.");
    }

    public static class DeletedItem
    {
        public static Error NotFound
            => Error.NotFound("DeletedItem.NotFound", "This item is not in your deleted items anymore.");

        public static Error CapitalDeleted(string name)
            => Error.Conflict("DeletedItem.CapitalDeleted", $"Restore the capital \"{name}\" first.");

        public static Error CategoryDeleted(string name)
            => Error.Conflict("DeletedItem.CategoryDeleted", $"Restore the category \"{name}\" first.");
    }

    public static class Anonymous
    {
        public static Error LimitReached
            => Error.BadRequest("Anonymous.LimitReached", "Anonymous users can create up to 3 items per entity. Sign in to remove this limit.");

        public static Error NameInvalid
            => Error.Failure("Anonymous.NameInvalid", "Server failure. Anonymous user name is invalid.");
    }
}
