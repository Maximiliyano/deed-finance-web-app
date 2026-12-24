namespace Deed.Application.BankContacts.Reapply;

internal sealed record BankReapplyOutcome(
    bool Applied,
    string? Reason)
{
    internal static BankReapplyOutcome Done { get; } = new(true, null);

    internal static BankReapplyOutcome Skipped(string? reason) => new(false, reason);
}
