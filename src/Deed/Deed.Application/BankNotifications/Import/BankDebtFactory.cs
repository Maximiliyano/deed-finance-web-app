using Deed.Domain.Entities;
using Deed.Domain.Enums;

namespace Deed.Application.BankNotifications.Import;

internal static class BankDebtFactory
{
    private const string Me = "Me";
    private const int MaxItemLength = 64;
    private const int MaxNoteLength = 512;

    internal static Debt Create(
        BankNotification notification,
        string person,
        CurrencyType currency,
        int? capitalId,
        int? contactId)
    {
        var incoming = notification.Direction == BankTransactionDirection.Incoming;

        return new Debt
        {
            Item = BankText.Clip(person, MaxItemLength)!,
            Amount = notification.Amount,
            Currency = currency,
            Source = incoming ? person : Me,
            Recipient = incoming ? Me : person,
            BorrowedAt = notification.OccurredAt,
            Note = BankText.Clip(notification.Purpose, MaxNoteLength),
            Direction = incoming ? DebtDirection.Borrowed : DebtDirection.Lent,
            CapitalId = capitalId,
            BankExternalId = notification.ExternalId,
            ContactId = contactId,
            CreatedBy = notification.CreatedBy
        };
    }
}
