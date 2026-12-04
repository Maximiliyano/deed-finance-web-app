using Deed.Domain.Results;

namespace Deed.Domain.Errors;

public static partial class DomainErrors
{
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
}
