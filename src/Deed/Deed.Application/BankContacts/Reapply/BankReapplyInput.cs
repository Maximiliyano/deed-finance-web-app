using Deed.Application.Abstractions.Settings;
using Deed.Domain.Entities;

namespace Deed.Application.BankContacts.Reapply;

internal sealed record BankReapplyInput(
    IReadOnlyList<BankNotification> Notifications,
    IReadOnlyDictionary<int, BankConnection> Connections,
    IReadOnlyList<BankContact> Contacts,
    IReadOnlyList<Debt> OpenDebts,
    IReadOnlyDictionary<string, int> RecordCategories,
    int? GiftExpenseCategoryId,
    int? GiftIncomeCategoryId,
    BankPairingSettings Settings);
