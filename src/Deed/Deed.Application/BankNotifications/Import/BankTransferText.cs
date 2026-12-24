using System.Collections.Frozen;
using Deed.Domain.Entities;

namespace Deed.Application.BankNotifications.Import;

internal static class BankTransferText
{
    private static readonly FrozenSet<string> Cues = new[]
    {
        "переказ", "перерахування", "перевод", "p2p", "transfer", "на", "з", "від", "до", "свою", "власну", "своєї", "власної",
        "свій", "власний", "картку", "карту", "картки", "карти", "карта", "картка", "карткою", "рахунок", "рахунку", "між",
        "своїми", "власними", "зняття", "поповнення", "card", "own", "to", "from", "account", "between", "my", "accounts",
        "коштів", "кошти", "грошей"
    }.ToFrozenSet(StringComparer.Ordinal);

    internal static bool IsAnonymous(BankNotification notification)
    {
        var tokens = BankCategoryResolver
            .Normalize(notification.Counterparty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);

        return tokens.All(token => Cues.Contains(token) || token.All(char.IsAsciiDigit));
    }
}
