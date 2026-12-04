namespace Deed.Application.BankNotifications.Ai;

public sealed record CategoryClassificationRequest(
    string Counterparty,
    string? Purpose,
    int? Mcc,
    bool Outgoing,
    IReadOnlyList<string> Categories);
