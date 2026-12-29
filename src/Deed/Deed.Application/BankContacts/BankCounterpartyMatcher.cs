using System.Text.RegularExpressions;
using Deed.Application.BankNotifications.Import;
using Deed.Domain.Entities;
using Deed.Domain.Enums;

namespace Deed.Application.BankContacts;

internal static partial class BankCounterpartyMatcher
{
    private const int MinNameTokens = 2;
    private const int MaxPhoneDigits = 13;

    internal static BankCounterpartyMatch? Match(
        BankNotification notification,
        IReadOnlyList<BankContact> contacts)
    {
        if (contacts.Count == 0)
        {
            return null;
        }

        var text = $"{notification.Counterparty} {notification.Purpose}";

        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var byIdentifier = MatchByIdentifier(text, contacts);

        if (byIdentifier.Count > 0)
        {
            return byIdentifier.Select(m => m.Contact.Id).Distinct().Count() == 1 ? byIdentifier[0] : null;
        }

        var transferLike = notification.Type == BankTransactionType.Transfer || TransferCue().IsMatch(text);
        var byName = MatchByName(text, transferLike, contacts);

        return byName.Count == 1 ? new BankCounterpartyMatch(byName[0], null) : null;
    }

    internal static bool MentionsOwnAccount(
        BankNotification notification,
        BankOwnIdentifiers own)
    {
        if (own.IsEmpty)
        {
            return false;
        }

        var text = $"{notification.Counterparty} {notification.Purpose} {notification.CounterpartyAccount}";

        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var iban = BankIdentifierNormalizer.AlphaNumeric(text);

        return CardTails(text).Overlaps(own.CardTails)
            || own.Ibans.Any(i => iban.Contains(i, StringComparison.Ordinal));
    }

    private static List<BankCounterpartyMatch> MatchByIdentifier(
        string text,
        IReadOnlyList<BankContact> contacts)
    {
        var cards = CardTails(text);
        var phones = PhoneTails(text);
        var iban = BankIdentifierNormalizer.AlphaNumeric(text);
        var matches = new List<BankCounterpartyMatch>();

        foreach (var contact in contacts)
        {
            foreach (var identifier in contact.Identifiers)
            {
                var matched = identifier.Type switch
                {
                    BankContactIdentifierType.Card => cards.Contains(identifier.Value),
                    BankContactIdentifierType.Phone => phones.Contains(identifier.Value),
                    BankContactIdentifierType.Iban => iban.Contains(identifier.Value, StringComparison.Ordinal),
                    _ => false
                };

                if (matched)
                {
                    matches.Add(new BankCounterpartyMatch(contact, identifier));
                }
            }
        }

        return matches;
    }

    private static List<BankContact> MatchByName(
        string text,
        bool transferLike,
        IReadOnlyList<BankContact> contacts)
    {
        var normalized = BankCategoryResolver.Normalize(text);
        var matches = new List<BankContact>();

        foreach (var contact in contacts.Where(c => transferLike || !c.IsOwn))
        {
            var tokens = BankCategoryResolver.Normalize(contact.Name).Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (tokens.Length >= MinNameTokens && tokens.All(t => normalized.Contains($" {t} ", StringComparison.Ordinal)))
            {
                matches.Add(contact);
            }
        }

        return matches;
    }

    private static HashSet<string> CardTails(string text)
    {
        var tails = new HashSet<string>(StringComparer.Ordinal);

        foreach (Match match in FullCard().Matches(text))
        {
            var digits = BankIdentifierNormalizer.Digits(match.Value);

            tails.Add(digits[^BankIdentifierNormalizer.CardLength..]);
        }

        foreach (Match match in MaskedCard().Matches(text))
        {
            tails.Add(match.Groups[1].Value);
        }

        foreach (Match match in KeywordCard().Matches(text))
        {
            tails.Add(match.Groups[1].Value);
        }

        return tails;
    }

    private static HashSet<string> PhoneTails(string text)
    {
        var tails = new HashSet<string>(StringComparer.Ordinal);

        foreach (Match match in PhoneNumber().Matches(text))
        {
            var digits = BankIdentifierNormalizer.Digits(match.Value);

            if (digits.Length is >= BankIdentifierNormalizer.PhoneLength and <= MaxPhoneDigits)
            {
                tails.Add(digits[^BankIdentifierNormalizer.PhoneLength..]);
            }
        }

        return tails;
    }

    [GeneratedRegex(@"(?<!\d)\d(?:[ \-]?\d){12,18}(?!\d)", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex FullCard();

    [GeneratedRegex(@"[*xX×….]\s?(\d{4})(?!\d)", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex MaskedCard();

    [GeneratedRegex(@"(?<![\p{L}\d])(?:від|з\s+картки|з\s+карти|на\s+картку|на\s+карту|картк[аиу]|карт[уи]|card|from|to)\s*[:\-]?\s*(\d{4})(?!\d)", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 100)]
    private static partial Regex KeywordCard();

    [GeneratedRegex(@"(?<![\p{L}\d])(?:від|з\s+картки|на\s+картку|переказ|from|transfer)(?![\p{L}\d])", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 100)]
    private static partial Regex TransferCue();

    [GeneratedRegex(@"\+?\d[\d \-()]{7,}\d", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex PhoneNumber();
}
