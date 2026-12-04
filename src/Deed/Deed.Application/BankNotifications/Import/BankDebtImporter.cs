using Deed.Application.BankRules;
using Deed.Application.Capitals.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;

namespace Deed.Application.BankNotifications.Import;

internal sealed class BankDebtImporter(
    ICapitalRepository capitalRepository,
    BankCountedRecordRemover recordRemover,
    IDebtRepository debtRepository)
    : IBankDebtImporter
{
    private const string Me = "Me";
    private const string UnknownParty = "Unknown";
    private const int MaxItemLength = 64;
    private const int MaxNoteLength = 512;

    public async Task<Result> ImportAsync(
        BankConnection connection,
        BankNotification notification,
        CancellationToken cancellationToken)
    {
        if (notification.Kind != BankNotificationKind.Transaction
            || notification.Direction == BankTransactionDirection.None
            || notification.ImportStatus is not (BankImportStatus.Pending or BankImportStatus.Imported))
        {
            return Result.Failure(DomainErrors.Bank.NotPending);
        }

        if (connection.CapitalId is not { } capitalId)
        {
            return Result.Failure(DomainErrors.Bank.CapitalNotLinked);
        }

        var bankCapital = await capitalRepository
            .GetAsync(new CapitalByIdSpecification(capitalId, notification.CreatedBy, tracking: true), cancellationToken)
            .ConfigureAwait(false);

        if (bankCapital is null)
        {
            return Result.Failure(DomainErrors.General.NotFound("capital"));
        }

        if (!Enum.TryParse<CurrencyType>(notification.Currency, true, out var currency) || currency != bankCapital.Currency)
        {
            return Result.Failure(DomainErrors.Bank.CurrencyMismatch);
        }

        var incoming = notification.Direction == BankTransactionDirection.Incoming;

        if (!incoming && bankCapital.OnlyForSavings)
        {
            return Result.Failure(DomainErrors.Capital.ForSavingsOnly);
        }

        if (notification.ImportStatus == BankImportStatus.Imported
            && !await recordRemover.RemoveAsync(notification, bankCapital, incoming, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure(DomainErrors.Bank.NotConvertible);
        }

        bankCapital.Balance += incoming ? notification.Amount : -notification.Amount;

        var person = BankRuleManager.NameOf(notification) ?? UnknownParty;
        var note = Truncate(notification.Purpose, MaxNoteLength);

        debtRepository.Create(new Debt
        {
            Item = Truncate(person, MaxItemLength)!,
            Amount = notification.Amount,
            Currency = currency,
            Source = incoming ? person : Me,
            Recipient = incoming ? Me : person,
            BorrowedAt = notification.OccurredAt,
            Note = note,
            Direction = incoming ? DebtDirection.Borrowed : DebtDirection.Lent,
            CapitalId = bankCapital.Id,
            BankExternalId = notification.ExternalId,
            CreatedBy = notification.CreatedBy
        });

        notification.ImportStatus = BankImportStatus.Imported;

        return Result.Success();
    }

    private static string? Truncate(
        string? text,
        int maxLength)
    {
        var trimmed = text?.Trim();

        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
