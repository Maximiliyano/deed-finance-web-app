using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.BankConnections.Specifications;
using Deed.Application.BankNotifications.Import;
using Deed.Application.BankNotifications.Specifications;
using Deed.Application.BankRules;
using Deed.Application.Categories.Specifications;
using Deed.Application.Expenses.Specifications;
using Deed.Application.Incomes.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.BankNotifications.Commands.ImportAsCategory;

internal sealed class ImportBankNotificationAsCategoryCommandHandler(
    IUser user,
    IBankNotificationRepository notificationRepository,
    IBankConnectionRepository connectionRepository,
    ICategoryRepository categoryRepository,
    IExpenseRepository expenseRepository,
    IIncomeRepository incomeRepository,
    IBankTransactionImporter importer,
    BankRuleManager rules,
    IUnitOfWork unitOfWork)
    : ICommandHandler<ImportBankNotificationAsCategoryCommand, int>
{
    public async Task<Result<int>> Handle(
        ImportBankNotificationAsCategoryCommand command,
        CancellationToken cancellationToken)
    {
        var notification = await notificationRepository
            .GetAsync(new BankNotificationsByUserSpecification(user.Id, ids: [command.Id], tracking: true), cancellationToken)
            .ConfigureAwait(false);

        if (notification is null)
        {
            return Result.Failure<int>(DomainErrors.General.NotFound(nameof(notification)));
        }

        if (notification.BankConnectionId is not { } connectionId)
        {
            return Result.Failure<int>(DomainErrors.Bank.CapitalNotLinked);
        }

        var connection = await connectionRepository
            .GetAsync(new BankConnectionByIdSpecification(connectionId, user.Id), cancellationToken)
            .ConfigureAwait(false);

        if (connection is null || connection.IsExcluded)
        {
            return Result.Failure<int>(DomainErrors.Bank.NotConnected);
        }

        var category = await categoryRepository
            .GetAsync(new CategoryByIdSpecification(command.CategoryId), cancellationToken)
            .ConfigureAwait(false);

        if (category is null)
        {
            return Result.Failure<int>(DomainErrors.General.NotFound(nameof(category)));
        }

        var expected = notification.Direction == BankTransactionDirection.Outgoing ? CategoryType.Expenses : CategoryType.Incomes;

        if (category.Type != expected)
        {
            return Result.Failure<int>(DomainErrors.Bank.CategoryTypeMismatch);
        }

        var counterparty = command.RememberRule ? command.RuleText?.Trim() ?? BankRuleManager.NameOf(notification) : null;

        if (command.RememberRule && counterparty is null)
        {
            return Result.Failure<int>(DomainErrors.Bank.RuleNeedsCounterparty);
        }

        if (command.RememberRule && command.RuleText is not null && !BankRuleManager.IsUsableText(notification, counterparty!))
        {
            return Result.Failure<int>(DomainErrors.Bank.RuleTextNotInTransaction);
        }

        var applied = await ApplyAsync(connection, notification, command.CategoryId, cancellationToken).ConfigureAwait(false);

        if (!applied.IsSuccess)
        {
            return Result.Failure<int>(applied.Errors);
        }

        notification.IsRead = true;

        var changed = 1;

        if (counterparty is not null)
        {
            await rules.SaveAsync(counterparty, notification.Direction, BankRuleAction.Category, null, command.CategoryId, cancellationToken).ConfigureAwait(false);

            if (command.ConvertPast)
            {
                changed += await rules
                    .ConvertPastAsync(
                        notification,
                        counterparty,
                        async (other, candidate) => (await ApplyAsync(other, candidate, command.CategoryId, cancellationToken).ConfigureAwait(false)).IsSuccess,
                        cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Information("Bank transaction {ExternalId} of {User} recorded in category {Category}, {Count} changed in total", notification.ExternalId, user.Id, command.CategoryId, changed);

        return Result.Success(changed);
    }

    private async Task<Result> ApplyAsync(
        BankConnection connection,
        BankNotification notification,
        int categoryId,
        CancellationToken cancellationToken)
    {
        if (notification.ImportStatus == BankImportStatus.Pending)
        {
            return await importer.ImportAsync(connection, notification, categoryId, cancellationToken).ConfigureAwait(false);
        }

        if (notification.ImportStatus != BankImportStatus.Imported)
        {
            return Result.Failure(DomainErrors.Bank.NotPending);
        }

        if (connection.CapitalId is not { } capitalId)
        {
            return Result.Failure(DomainErrors.Bank.CapitalNotLinked);
        }

        if (notification.Direction == BankTransactionDirection.Incoming)
        {
            var income = (await incomeRepository
                .GetAllAsync(new IncomeByBankExternalIdSpecification(notification.CreatedBy, capitalId, notification.ExternalId), cancellationToken)
                .ConfigureAwait(false)).FirstOrDefault();

            if (income is null)
            {
                return Result.Failure(DomainErrors.Bank.NotConvertible);
            }

            income.CategoryId = categoryId;

            return Result.Success();
        }

        var expense = (await expenseRepository
            .GetAllAsync(new ExpenseByBankExternalIdSpecification(notification.CreatedBy, capitalId, notification.ExternalId), cancellationToken)
            .ConfigureAwait(false)).FirstOrDefault();

        if (expense is null)
        {
            return Result.Failure(DomainErrors.Bank.NotConvertible);
        }

        expense.CategoryId = categoryId;

        return Result.Success();
    }
}
