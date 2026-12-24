using Deed.Application.Expenses.Specifications;
using Deed.Application.Incomes.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;

namespace Deed.Application.BankNotifications.Import;

internal sealed class BankCountedRecords(
    IExpenseRepository expenseRepository,
    IIncomeRepository incomeRepository)
{
    internal static string? BuildPurpose(BankNotification notification)
    {
        var parts = new[] { notification.Counterparty, notification.Purpose }
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(p => p!.Trim());

        return BankText.Clip(string.Join(" - ", parts), BankText.MaxPurposeLength);
    }

    internal void Create(
        BankNotification notification,
        int capitalId,
        int categoryId)
    {
        var purpose = BuildPurpose(notification);

        if (notification.Direction == BankTransactionDirection.Outgoing)
        {
            expenseRepository.Create(new Expense
            {
                Amount = notification.Amount,
                PaymentDate = notification.OccurredAt,
                CategoryId = categoryId,
                CapitalId = capitalId,
                Purpose = purpose,
                BankExternalId = notification.ExternalId,
                CreatedBy = notification.CreatedBy
            });

            return;
        }

        incomeRepository.Create(new Income
        {
            Amount = notification.Amount,
            PaymentDate = notification.OccurredAt,
            CategoryId = categoryId,
            CapitalId = capitalId,
            Purpose = purpose,
            BankExternalId = notification.ExternalId,
            CreatedBy = notification.CreatedBy
        });
    }

    internal async Task<HashSet<string>> GetExternalIdsAsync(
        int capitalId,
        CancellationToken cancellationToken)
    {
        var ids = new HashSet<string>(
            await expenseRepository.GetBankExternalIdsAsync(capitalId, cancellationToken).ConfigureAwait(false),
            StringComparer.Ordinal);

        ids.UnionWith(await incomeRepository.GetBankExternalIdsAsync(capitalId, cancellationToken).ConfigureAwait(false));

        return ids;
    }

    internal async Task<bool> CanRemoveAsync(
        BankNotification notification,
        int capitalId,
        CancellationToken cancellationToken)
        => notification.Direction == BankTransactionDirection.Incoming
            ? await FindIncomeAsync(notification, capitalId, cancellationToken).ConfigureAwait(false) is not null
            : await FindExpenseAsync(notification, capitalId, cancellationToken).ConfigureAwait(false) is not null;

    internal async Task<bool> RemoveAsync(
        BankNotification notification,
        Capital bankCapital,
        CancellationToken cancellationToken)
    {
        if (notification.Direction == BankTransactionDirection.Incoming)
        {
            var income = await FindIncomeAsync(notification, bankCapital.Id, cancellationToken).ConfigureAwait(false);

            if (income is null)
            {
                return false;
            }

            bankCapital.Balance -= income.Amount;
            incomeRepository.Delete(income);

            return true;
        }

        var expense = await FindExpenseAsync(notification, bankCapital.Id, cancellationToken).ConfigureAwait(false);

        if (expense is null)
        {
            return false;
        }

        bankCapital.Balance += expense.Amount;
        expenseRepository.Delete(expense);

        return true;
    }

    internal async Task<bool> ChangeCategoryAsync(
        BankNotification notification,
        int capitalId,
        int categoryId,
        CancellationToken cancellationToken)
    {
        if (notification.Direction == BankTransactionDirection.Incoming)
        {
            var income = await FindIncomeAsync(notification, capitalId, cancellationToken).ConfigureAwait(false);

            if (income is null)
            {
                return false;
            }

            income.CategoryId = categoryId;

            return true;
        }

        var expense = await FindExpenseAsync(notification, capitalId, cancellationToken).ConfigureAwait(false);

        if (expense is null)
        {
            return false;
        }

        expense.CategoryId = categoryId;

        return true;
    }

    private async Task<Expense?> FindExpenseAsync(
        BankNotification notification,
        int capitalId,
        CancellationToken cancellationToken)
        => (await expenseRepository
            .GetAllAsync(new ExpenseByBankExternalIdSpecification(notification.CreatedBy, capitalId, notification.ExternalId), cancellationToken)
            .ConfigureAwait(false)).FirstOrDefault();

    private async Task<Income?> FindIncomeAsync(
        BankNotification notification,
        int capitalId,
        CancellationToken cancellationToken)
        => (await incomeRepository
            .GetAllAsync(new IncomeByBankExternalIdSpecification(notification.CreatedBy, capitalId, notification.ExternalId), cancellationToken)
            .ConfigureAwait(false)).FirstOrDefault();
}
