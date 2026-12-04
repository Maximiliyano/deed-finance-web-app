using Deed.Domain.Enums;

namespace Deed.Application.BankContacts;

internal static class BankIdentifierNormalizer
{
    internal const int CardLength = 4;
    internal const int PhoneLength = 9;
    internal const int MinIbanLength = 8;

    internal static string? Normalize(
        BankContactIdentifierType type,
        string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        switch (type)
        {
            case BankContactIdentifierType.Card:
                var cardDigits = Digits(raw);

                return cardDigits.Length >= CardLength ? cardDigits[^CardLength..] : null;
            case BankContactIdentifierType.Phone:
                var phoneDigits = Digits(raw);

                return phoneDigits.Length >= PhoneLength ? phoneDigits[^PhoneLength..] : null;
            case BankContactIdentifierType.Iban:
                var iban = AlphaNumeric(raw);

                return iban.Length >= MinIbanLength ? iban : null;
            default:
                return null;
        }
    }

    internal static string Digits(string text)
        => string.Concat(text.Where(char.IsAsciiDigit));

    internal static string AlphaNumeric(string text)
        => string.Concat(text.Where(char.IsAsciiLetterOrDigit)).ToUpperInvariant();
}
