using System.Text.RegularExpressions;
using Deed.Domain.Entities;

namespace Deed.Application.BankContacts;

internal static partial class BankOwnIdentifiersBuilder
{
    internal static BankOwnIdentifiers Build(IEnumerable<BankConnection> connections)
    {
        var cards = new HashSet<string>(StringComparer.Ordinal);
        var ibans = new HashSet<string>(StringComparer.Ordinal);

        foreach (var connection in connections)
        {
            var iban = BankIdentifierNormalizer.AlphaNumeric(connection.AccountIban);

            if (iban.Length >= BankIdentifierNormalizer.MinIbanLength)
            {
                ibans.Add(iban);
            }

            foreach (Match match in CardTail().Matches(connection.Label))
            {
                cards.Add(match.Value);
            }
        }

        return new BankOwnIdentifiers(cards, ibans);
    }

    [GeneratedRegex(@"(?<!\d)\d{4}(?!\d)", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex CardTail();
}
