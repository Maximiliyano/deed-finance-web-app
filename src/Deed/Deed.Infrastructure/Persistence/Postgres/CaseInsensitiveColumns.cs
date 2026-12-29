using Deed.Domain.Entities;

namespace Deed.Infrastructure.Persistence.Postgres;

internal static class CaseInsensitiveColumns
{
    public static IReadOnlyList<(Type Entity, string Property)> All { get; } =
    [
        (typeof(Tag), nameof(Tag.Name)),
        (typeof(Category), nameof(Category.Name)),
        (typeof(Capital), nameof(Capital.Name)),
        (typeof(UtilityBill), nameof(UtilityBill.Name)),
        (typeof(BankAccount), nameof(BankAccount.Iban)),
        (typeof(BankConnection), nameof(BankConnection.AccountIban)),
        (typeof(BankConnection), nameof(BankConnection.WebhookKey)),
        (typeof(BankConnection), nameof(BankConnection.ProviderAccountId)),
        (typeof(BankContact), nameof(BankContact.Name)),
        (typeof(UserSettings), nameof(UserSettings.Email)),
        (typeof(BankRule), nameof(BankRule.Counterparty)),
        (typeof(BankContactIdentifier), nameof(BankContactIdentifier.Value)),
        (typeof(BankNotification), nameof(BankNotification.ExternalId)),
        (typeof(Expense), nameof(Expense.BankExternalId)),
        (typeof(Income), nameof(Income.BankExternalId)),
        (typeof(Debt), nameof(Debt.BankExternalId)),
        (typeof(Debt), nameof(Debt.RepaidByExternalId)),
        (typeof(Transfer), nameof(Transfer.BankExternalId)),
        (typeof(Transfer), nameof(Transfer.PairedExternalId))
    ];
}
