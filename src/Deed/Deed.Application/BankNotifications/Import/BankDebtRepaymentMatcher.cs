using System.Text.RegularExpressions;
using Deed.Domain.Entities;
using Deed.Domain.Enums;

namespace Deed.Application.BankNotifications.Import;

internal static partial class BankDebtRepaymentMatcher
{
    internal static BankRepaymentResult Match(
        BankNotification notification,
        bool byIdentifier,
        IReadOnlyList<Debt> openDebts,
        int? connectionCapitalId,
        int maxDays)
    {
        var closes = notification.Direction == BankTransactionDirection.Incoming ? DebtDirection.Lent : DebtDirection.Borrowed;
        var opposite = openDebts.Where(d => d.Direction == closes).ToList();

        if (opposite.Count == 0)
        {
            return BankRepaymentResult.NotApplicable;
        }

        if (!byIdentifier || opposite.Count != 1 || opposite[0].BankExternalId is null)
        {
            return BankRepaymentResult.NeedsYou;
        }

        var debt = opposite[0];

        var exact = debt.Amount == notification.Amount
            && string.Equals(debt.Currency.ToString(), notification.Currency, StringComparison.OrdinalIgnoreCase)
            && debt.CapitalId is not null
            && debt.CapitalId == connectionCapitalId
            && notification.OccurredAt > debt.BorrowedAt
            && notification.OccurredAt <= debt.BorrowedAt.AddDays(maxDays)
            && !OtherIntent().IsMatch($"{notification.Counterparty} {notification.Purpose}");

        return exact ? new BankRepaymentResult(debt, false) : BankRepaymentResult.NeedsYou;
    }

    [GeneratedRegex(@"подар|дарун|дарую|gift|present|birthday|день\s+народження|з\s+днем|на\s+весілля", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex OtherIntent();
}
