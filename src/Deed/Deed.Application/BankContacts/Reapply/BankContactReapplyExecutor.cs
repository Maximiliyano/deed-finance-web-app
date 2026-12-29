using Deed.Application.BankNotifications.Import;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;

namespace Deed.Application.BankContacts.Reapply;

internal sealed class BankContactReapplyExecutor(
    IBankOwnTransferImporter ownTransferImporter,
    IBankPersonImporter personImporter,
    IBankTransactionImporter transactionImporter,
    BankCountedRecords records,
    IUnitOfWork unitOfWork)
{
    private const string NotApplied = "NotApplied";
    private const string RecordMissing = "RecordMissing";

    internal async Task<BankReapplyOutcome> ApplyAsync(
        BankReapplyAction action,
        IReadOnlyDictionary<int, BankConnection> connections,
        CancellationToken cancellationToken)
    {
        var connection = connections[action.Notification.BankConnectionId!.Value];

        var outcome = action.Kind switch
        {
            BankReapplyKind.NeedsYou => BankReapplyOutcome.Skipped(action.Reason),
            BankReapplyKind.LinkDebt => Link(action),
            BankReapplyKind.OwnTransfer => await PairAsync(action, connection, connections, cancellationToken).ConfigureAwait(false),
            BankReapplyKind.Gift => await GiftAsync(action, connection, cancellationToken).ConfigureAwait(false),
            _ => await PersonAsync(action, connection, cancellationToken).ConfigureAwait(false)
        };

        if (outcome.Applied)
        {
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return outcome;
    }

    private static BankReapplyOutcome Link(BankReapplyAction action)
    {
        action.Debt!.ContactId = action.Match!.Contact.Id;

        return BankReapplyOutcome.Done;
    }

    private async Task<BankReapplyOutcome> PairAsync(
        BankReapplyAction action,
        BankConnection connection,
        IReadOnlyDictionary<int, BankConnection> connections,
        CancellationToken cancellationToken)
    {
        var other = action.Other!;
        var paired = await ownTransferImporter
            .PairKnownAsync(connection, action.Notification, connections[other.BankConnectionId!.Value], other, cancellationToken)
            .ConfigureAwait(false);

        return paired ? BankReapplyOutcome.Done : BankReapplyOutcome.Skipped(NotApplied);
    }

    private async Task<BankReapplyOutcome> PersonAsync(
        BankReapplyAction action,
        BankConnection connection,
        CancellationToken cancellationToken)
    {
        var decision = await personImporter
            .TryAsync(connection, action.Notification, action.Match!, cancellationToken)
            .ConfigureAwait(false);

        return decision.Terminal is { IsSuccess: true }
            ? BankReapplyOutcome.Done
            : BankReapplyOutcome.Skipped(decision.Terminal?.Errors.FirstOrDefault()?.Code ?? NotApplied);
    }

    private async Task<BankReapplyOutcome> GiftAsync(
        BankReapplyAction action,
        BankConnection connection,
        CancellationToken cancellationToken)
    {
        var notification = action.Notification;
        var categoryId = action.CategoryId!.Value;

        if (notification.ImportStatus == BankImportStatus.Pending)
        {
            var imported = await transactionImporter
                .ImportAsync(connection, notification, categoryId, cancellationToken)
                .ConfigureAwait(false);

            return imported.IsSuccess
                ? BankReapplyOutcome.Done
                : BankReapplyOutcome.Skipped(imported.Errors.FirstOrDefault()?.Code ?? NotApplied);
        }

        return await records.ChangeCategoryAsync(notification, connection.CapitalId!.Value, categoryId, cancellationToken).ConfigureAwait(false)
            ? BankReapplyOutcome.Done
            : BankReapplyOutcome.Skipped(RecordMissing);
    }
}
