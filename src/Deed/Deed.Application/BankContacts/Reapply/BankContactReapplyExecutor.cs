using Deed.Application.BankNotifications.Import;
using Deed.Application.Expenses.Specifications;
using Deed.Application.Incomes.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;

namespace Deed.Application.BankContacts.Reapply;

internal sealed class BankContactReapplyExecutor(
    IBankOwnTransferImporter ownTransferImporter,
    IBankPersonImporter personImporter,
    IBankTransactionImporter transactionImporter,
    IExpenseRepository expenseRepository,
    IIncomeRepository incomeRepository,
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

        return action.Kind switch
        {
            BankReapplyKind.NeedsYou => new BankReapplyOutcome(false, action.Reason),
            BankReapplyKind.LinkDebt => await LinkAsync(action, cancellationToken).ConfigureAwait(false),
            BankReapplyKind.OwnTransfer => await PairAsync(action, connection, connections, cancellationToken).ConfigureAwait(false),
            BankReapplyKind.Gift => await GiftAsync(action, connection, cancellationToken).ConfigureAwait(false),
            _ => await PersonAsync(action, connection, cancellationToken).ConfigureAwait(false)
        };
    }

    private async Task<BankReapplyOutcome> LinkAsync(
        BankReapplyAction action,
        CancellationToken cancellationToken)
    {
        action.Debt!.ContactId = action.Match!.Contact.Id;

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new BankReapplyOutcome(true, null);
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

        if (!paired)
        {
            return new BankReapplyOutcome(false, NotApplied);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new BankReapplyOutcome(true, null);
    }

    private async Task<BankReapplyOutcome> PersonAsync(
        BankReapplyAction action,
        BankConnection connection,
        CancellationToken cancellationToken)
    {
        var decision = await personImporter
            .TryAsync(connection, action.Notification, action.Match!, cancellationToken)
            .ConfigureAwait(false);

        if (decision.Terminal is not { IsSuccess: true })
        {
            return new BankReapplyOutcome(false, decision.Terminal?.Errors.FirstOrDefault()?.Code ?? NotApplied);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new BankReapplyOutcome(true, null);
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

            if (!imported.IsSuccess)
            {
                return new BankReapplyOutcome(false, imported.Errors.FirstOrDefault()?.Code ?? NotApplied);
            }
        }
        else if (!await ChangeCategoryAsync(notification, connection.CapitalId!.Value, categoryId, cancellationToken).ConfigureAwait(false))
        {
            return new BankReapplyOutcome(false, RecordMissing);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new BankReapplyOutcome(true, null);
    }

    private async Task<bool> ChangeCategoryAsync(
        BankNotification notification,
        int capitalId,
        int categoryId,
        CancellationToken cancellationToken)
    {
        if (notification.Direction == BankTransactionDirection.Outgoing)
        {
            var expense = (await expenseRepository
                .GetAllAsync(new ExpenseByBankExternalIdSpecification(notification.CreatedBy, capitalId, notification.ExternalId), cancellationToken)
                .ConfigureAwait(false)).FirstOrDefault();

            if (expense is null)
            {
                return false;
            }

            expense.CategoryId = categoryId;

            return true;
        }

        var income = (await incomeRepository
            .GetAllAsync(new IncomeByBankExternalIdSpecification(notification.CreatedBy, capitalId, notification.ExternalId), cancellationToken)
            .ConfigureAwait(false)).FirstOrDefault();

        if (income is null)
        {
            return false;
        }

        income.CategoryId = categoryId;

        return true;
    }
}
