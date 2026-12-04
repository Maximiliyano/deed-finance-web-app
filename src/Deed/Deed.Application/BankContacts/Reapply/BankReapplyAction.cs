using Deed.Domain.Entities;

namespace Deed.Application.BankContacts.Reapply;

internal sealed record BankReapplyAction(
    BankReapplyKind Kind,
    BankNotification Notification,
    BankNotification? Other = null,
    BankCounterpartyMatch? Match = null,
    Debt? Debt = null,
    int? CategoryId = null,
    string? Reason = null);
