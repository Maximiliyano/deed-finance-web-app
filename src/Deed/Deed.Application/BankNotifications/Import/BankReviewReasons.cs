using System.Collections.Frozen;
using Deed.Domain.Errors;
using Deed.Domain.Results;

namespace Deed.Application.BankNotifications.Import;

internal static class BankReviewReasons
{
    private static readonly FrozenSet<string> Codes = new[]
    {
        DomainErrors.Bank.WaitingForPair.Code,
        DomainErrors.Bank.PairAmbiguous.Code,
        DomainErrors.Bank.TransferNeedsAccount.Code,
        DomainErrors.Bank.ContactNeedsChoice.Code,
        DomainErrors.Bank.RepaymentUnclear.Code
    }.ToFrozenSet(StringComparer.Ordinal);

    internal static string? Of(Result failure)
        => failure.Errors.FirstOrDefault()?.Code is { } code && Codes.Contains(code) ? code : null;
}
