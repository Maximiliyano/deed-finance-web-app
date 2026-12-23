using Deed.Application.BankRules;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;

namespace Deed.Application.BankNotifications.Import;

internal sealed class BankDebtImporter(
    ICapitalRepository capitalRepository,
    BankCountedRecords records,
    IDebtRepository debtRepository)
    : IBankDebtImporter
{
    private const string UnknownParty = "Unknown";

    public Task<Result> ImportAsync(
        BankConnection connection,
        BankNotification notification,
        CancellationToken cancellationToken)
        => RecordAsync(connection, notification, null, cancellationToken);

    public Task<Result> ImportForContactAsync(
        BankConnection connection,
        BankNotification notification,
        BankContact contact,
        CancellationToken cancellationToken)
        => RecordAsync(connection, notification, contact, cancellationToken);

    private async Task<Result> RecordAsync(
        BankConnection connection,
        BankNotification notification,
        BankContact? contact,
        CancellationToken cancellationToken)
    {
        if (!notification.IsConvertible())
        {
            return Result.Failure(DomainErrors.Bank.NotPending);
        }

        if (connection.CapitalId is not { } capitalId)
        {
            return Result.Failure(DomainErrors.Bank.CapitalNotLinked);
        }

        var bankCapital = await capitalRepository.GetTrackedAsync(capitalId, notification.CreatedBy, cancellationToken).ConfigureAwait(false);

        if (bankCapital is null)
        {
            return Result.Failure(DomainErrors.General.NotFound("capital"));
        }

        if (notification.CapitalConflict(bankCapital) is { } conflict)
        {
            return Result.Failure(conflict);
        }

        if (notification.ImportStatus == BankImportStatus.Imported
            && !await records.RemoveAsync(notification, bankCapital, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure(DomainErrors.Bank.NotConvertible);
        }

        notification.ApplyTo(bankCapital);

        var person = contact?.Name ?? BankRuleManager.NameOf(notification) ?? UnknownParty;

        debtRepository.Create(BankDebtFactory.Create(notification, person, bankCapital.Currency, bankCapital.Id, contact?.Id));

        notification.MarkImported();

        return Result.Success();
    }
}
