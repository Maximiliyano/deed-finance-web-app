using Deed.Application.Abstractions.Settings;
using Deed.Application.BankContacts;
using Deed.Application.Debts.Specifications;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Entities;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Microsoft.Extensions.Options;
using Serilog;

namespace Deed.Application.BankNotifications.Import;

internal sealed class BankPersonImporter(
    IDebtRepository debtRepository,
    ICapitalRepository capitalRepository,
    BankCountedRecords records,
    IBankDebtImporter debtImporter,
    IBankCategorySuggester suggester,
    IOptions<BankPairingSettings> settings)
    : IBankPersonImporter
{
    public async Task<BankAutomationDecision> TryAsync(
        BankConnection connection,
        BankNotification notification,
        BankCounterpartyMatch match,
        CancellationToken cancellationToken)
    {
        var contact = match.Contact;

        var openDebts = (await debtRepository
            .GetAllAsync(new OpenDebtsByContactSpecification(notification.CreatedBy, contact.Id), cancellationToken)
            .ConfigureAwait(false))
            .ToList();

        var repayment = BankDebtRepaymentMatcher.Match(notification, match.ByIdentifier, openDebts, connection.CapitalId, settings.Value.RepaymentMaxDays);

        if (repayment.Debt is { } debt)
        {
            return await CloseAsync(connection, notification, debt, cancellationToken).ConfigureAwait(false);
        }

        if (repayment.Unclear)
        {
            notification.SkipAutomation = true;

            return BankAutomationDecision.Stop(Result.Failure(DomainErrors.Bank.RepaymentUnclear));
        }

        return contact.Kind switch
        {
            BankContactKind.Debt => await RecordDebtAsync(connection, notification, contact, cancellationToken).ConfigureAwait(false),
            BankContactKind.Gift => await GiftAsync(notification, cancellationToken).ConfigureAwait(false),
            _ => BankAutomationDecision.Stop(Result.Failure(DomainErrors.Bank.ContactNeedsChoice))
        };
    }

    private async Task<BankAutomationDecision> CloseAsync(
        BankConnection connection,
        BankNotification notification,
        Debt debt,
        CancellationToken cancellationToken)
    {
        var capital = await capitalRepository
            .GetTrackedAsync(connection.CapitalId!.Value, notification.CreatedBy, cancellationToken)
            .ConfigureAwait(false);

        if (capital is null)
        {
            return BankAutomationDecision.Stop(Result.Failure(DomainErrors.General.NotFound("capital")));
        }

        if (notification.CapitalConflict(capital) is { } conflict)
        {
            return BankAutomationDecision.Stop(Result.Failure(conflict));
        }

        if (notification.ImportStatus == BankImportStatus.Imported
            && !await records.RemoveAsync(notification, capital, cancellationToken).ConfigureAwait(false))
        {
            return BankAutomationDecision.Stop(Result.Failure(DomainErrors.Bank.NotConvertible));
        }

        notification.ApplyTo(capital);

        debt.IsPaid = true;
        debt.RepaidByExternalId = notification.ExternalId;

        notification.MarkImported();

        Log.Information("Bank transaction {ExternalId} of {User} closed debt {DebtId}", notification.ExternalId, notification.CreatedBy, debt.Id);

        return BankAutomationDecision.Done;
    }

    private async Task<BankAutomationDecision> RecordDebtAsync(
        BankConnection connection,
        BankNotification notification,
        BankContact contact,
        CancellationToken cancellationToken)
    {
        var recorded = await debtImporter
            .ImportForContactAsync(connection, notification, contact, cancellationToken)
            .ConfigureAwait(false);

        return recorded.IsSuccess ? BankAutomationDecision.Done : BankAutomationDecision.Stop(recorded);
    }

    private async Task<BankAutomationDecision> GiftAsync(
        BankNotification notification,
        CancellationToken cancellationToken)
    {
        var gift = await suggester.ResolveConceptAsync(notification.Direction, BankCategoryConcept.Gifts, cancellationToken).ConfigureAwait(false);

        return gift is null ? BankAutomationDecision.Continue : BankAutomationDecision.WithCategory(gift.Id);
    }
}
