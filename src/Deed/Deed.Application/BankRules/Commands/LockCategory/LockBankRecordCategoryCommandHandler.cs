using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.BankNotifications.Commands.ImportAsCategory;
using Deed.Application.BankNotifications.Specifications;
using Deed.Application.Expenses.Specifications;
using Deed.Application.Incomes.Specifications;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using MediatR;

namespace Deed.Application.BankRules.Commands.LockCategory;

internal sealed class LockBankRecordCategoryCommandHandler(
    IUser user,
    IExpenseRepository expenseRepository,
    IIncomeRepository incomeRepository,
    IBankNotificationRepository notificationRepository,
    ISender sender)
    : ICommandHandler<LockBankRecordCategoryCommand, int>
{
    public async Task<Result<int>> Handle(
        LockBankRecordCategoryCommand command,
        CancellationToken cancellationToken)
    {
        string? externalId;

        if (command.ExpenseId is { } expenseId)
        {
            var expense = await expenseRepository.GetAsync(new ExpenseByIdSpecification(expenseId, user.Id), cancellationToken).ConfigureAwait(false);

            if (expense is null)
            {
                return Result.Failure<int>(DomainErrors.General.NotFound(nameof(expense)));
            }

            externalId = expense.BankExternalId;
        }
        else
        {
            var income = await incomeRepository.GetAsync(new IncomeByIdSpecification(command.IncomeId!.Value, user.Id), cancellationToken).ConfigureAwait(false);

            if (income is null)
            {
                return Result.Failure<int>(DomainErrors.General.NotFound(nameof(income)));
            }

            externalId = income.BankExternalId;
        }

        if (externalId is null)
        {
            return Result.Failure<int>(DomainErrors.Bank.NotConvertible);
        }

        var notification = await notificationRepository
            .GetAsync(new BankNotificationByExternalIdSpecification(user.Id, externalId), cancellationToken)
            .ConfigureAwait(false);

        if (notification is null)
        {
            return Result.Failure<int>(DomainErrors.General.NotFound(nameof(notification)));
        }

        return await sender
            .Send(new ImportBankNotificationAsCategoryCommand(notification.Id, command.CategoryId, true, command.ConvertPast, command.Text), cancellationToken)
            .ConfigureAwait(false);
    }
}
