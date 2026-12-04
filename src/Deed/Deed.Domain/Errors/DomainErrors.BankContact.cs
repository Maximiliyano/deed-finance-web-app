using Deed.Domain.Results;

namespace Deed.Domain.Errors;

public static partial class DomainErrors
{
    public static class BankContact
    {
        public static Error IdentifierTaken
            => Error.Conflict("BankContact.IdentifierTaken", "Another contact already uses this card, phone or IBAN.");

        public static Error OwnAlreadyExists
            => Error.Conflict("BankContact.OwnAlreadyExists", "Your own cards and phone are already saved, edit them instead.");

        public static Error InvalidIdentifier
            => Error.BadRequest("BankContact.InvalidIdentifier", "A card needs its last 4 digits, a phone at least 9 digits and an IBAN at least 8 characters.");
    }
}
