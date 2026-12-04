using Deed.Domain.Entities;

namespace Deed.Application.BankNotifications.Import;

internal sealed record BankRepaymentResult(
    Debt? Debt,
    bool Unclear)
{
    internal static BankRepaymentResult NotApplicable { get; } = new(null, false);

    internal static BankRepaymentResult NeedsYou { get; } = new(null, true);
}
