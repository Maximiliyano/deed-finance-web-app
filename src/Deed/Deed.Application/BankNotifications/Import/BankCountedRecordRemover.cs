using Deed.Application.Expenses.Specifications;
using Deed.Application.Incomes.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Repositories;

namespace Deed.Application.BankNotifications.Import;

internal sealed class BankCountedRecordRemover(
    IExpenseRepository expenseRepository,
    IIncomeRepository incomeRepository)
{
    internal async Task<bool> CanRemoveAsync(
        BankNotification notification,
        int capitalId,
        bool incoming,
        CancellationToken cancellationToken)
    {
        if (incoming)
        {
            return (await incomeRepository
                .GetAllAsync(new IncomeByBankExternalIdSpecification(notification.CreatedBy, capitalId, notification.ExternalId), cancellationToken)
                .ConfigureAwait(false)).Any();
        }

        return (await expenseRepository
            .GetAllAsync(new ExpenseByBankExternalIdSpecification(notification.CreatedBy, capitalId, notification.ExternalId), cancellationToken)
            .ConfigureAwait(false)).Any();
    }

    internal async Task<bool> RemoveAsync(
        BankNotification notification,
        Capital bankCapital,
        bool incoming,
        CancellationToken cancellationToken)
    {
        if (incoming)
        {
            var income = (await incomeRepository
                .GetAllAsync(new IncomeByBankExternalIdSpecification(notification.CreatedBy, bankCapital.Id, notification.ExternalId), cancellationToken)
                .ConfigureAwait(false)).FirstOrDefault();

            if (income is null)
            {
                return false;
            }

            bankCapital.Balance -= income.Amount;
            incomeRepository.Delete(income);

            return true;
        }

        var expense = (await expenseRepository
            .GetAllAsync(new ExpenseByBankExternalIdSpecification(notification.CreatedBy, bankCapital.Id, notification.ExternalId), cancellationToken)
            .ConfigureAwait(false)).FirstOrDefault();

        if (expense is null)
        {
            return false;
        }

        bankCapital.Balance += expense.Amount;
        expenseRepository.Delete(expense);

        return true;
    }
}
