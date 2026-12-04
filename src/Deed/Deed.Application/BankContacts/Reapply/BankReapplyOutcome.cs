namespace Deed.Application.BankContacts.Reapply;

internal sealed record BankReapplyOutcome(
    bool Applied,
    string? Reason);
