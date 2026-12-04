namespace Deed.Application.BankContacts.Responses;

public sealed record BankContactReapplyResponse(
    bool DryRun,
    int Planned,
    int Applied,
    int NeedsYou,
    IReadOnlyList<BankContactReapplyItemResponse> Items);
