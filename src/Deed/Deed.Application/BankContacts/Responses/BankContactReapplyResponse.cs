namespace Deed.Application.BankContacts.Responses;

public sealed record BankContactReapplyResponse(
    bool DryRun,
    int Planned,
    int Applied,
    int NeedsYou,
    BankContactReapplySkippedResponse Skipped,
    IReadOnlyList<BankContactReapplyItemResponse> Items);
