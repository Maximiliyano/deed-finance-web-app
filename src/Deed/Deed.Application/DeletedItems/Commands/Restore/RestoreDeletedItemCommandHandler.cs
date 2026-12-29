using System.Linq.Expressions;
using Deed.Application.Abstractions.Messaging;
using Deed.Application.Abstractions.Settings;
using Deed.Application.Auth;
using Deed.Application.DeletedItems.Responses;
using Deed.Application.Transfers;
using Deed.Domain.Entities;
using Deed.Domain.Errors;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Microsoft.Extensions.Options;
using Serilog;

namespace Deed.Application.DeletedItems.Commands.Restore;

internal sealed class RestoreDeletedItemCommandHandler(
    IDeletedItemRepository repository,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    IOptions<SoftDeleteSettings> options,
    IUser user)
    : ICommandHandler<RestoreDeletedItemCommand, RestoreDeletedItemResponse>
{
    public async Task<Result<RestoreDeletedItemResponse>> Handle(
        RestoreDeletedItemCommand command,
        CancellationToken cancellationToken)
    {
        var since = dateTimeProvider.UtcNow.AddMonths(-options.Value.RetentionMonths);

        var restored = command.Kind switch
        {
            DeletedItemKind.Capital => await RestoreCapitalAsync(command.Id, since, cancellationToken).ConfigureAwait(false),
            DeletedItemKind.Expense => await RestoreExpenseAsync(command.Id, since, cancellationToken).ConfigureAwait(false),
            DeletedItemKind.Income => await RestoreIncomeAsync(command.Id, since, cancellationToken).ConfigureAwait(false),
            DeletedItemKind.Transfer => await RestoreTransferAsync(command.Id, since, cancellationToken).ConfigureAwait(false),
            DeletedItemKind.UtilityBill => await RestoreUtilityBillAsync(command.Id, since, cancellationToken).ConfigureAwait(false),
            DeletedItemKind.Goal => await RestoreGoalAsync(command.Id, since, cancellationToken).ConfigureAwait(false),
            DeletedItemKind.Debt => await RestoreDebtAsync(command.Id, since, cancellationToken).ConfigureAwait(false),
            DeletedItemKind.BudgetEstimation => await RestoreEstimationAsync(command.Id, since, cancellationToken).ConfigureAwait(false),
            _ => Result.Failure<int>(DomainErrors.DeletedItem.NotFound)
        };

        if (!restored.IsSuccess)
        {
            return Result.Failure<RestoreDeletedItemResponse>(restored.Errors);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Information("Restored {Kind} {Id} ({Count} records)", command.Kind, command.Id, restored.Value);

        return Result.Success(new RestoreDeletedItemResponse(restored.Value));
    }

    private async Task<Result<int>> RestoreCapitalAsync(
        int id,
        DateTimeOffset since,
        CancellationToken cancellationToken)
    {
        var capital = await FindRestorableAsync<Capital>(id, since, cancellationToken).ConfigureAwait(false);

        if (capital is null)
        {
            return Result.Failure<int>(DomainErrors.DeletedItem.NotFound);
        }

        var children = await repository
            .GetDeletedWithCapitalAsync(capital.Id, capital.DeletedAt!.Value, user.Id, cancellationToken)
            .ConfigureAwait(false);

        var blocked = children.Expenses.Select(e => DeletedItemRules.CategoryBlock(e.Category))
            .Concat(children.Incomes.Select(i => DeletedItemRules.CategoryBlock(i.Category)))
            .Concat(children.UtilityBills.Select(b => DeletedItemRules.CategoryBlock(b.Category)))
            .FirstOrDefault(error => error is not null);

        if (blocked is not null)
        {
            return Result.Failure<int>(blocked);
        }

        var otherSides = children.Transfers.Select(t => t.OtherSide(capital)).OfType<Capital>().ToList();

        if (otherSides.Any(other => other.IsManaged))
        {
            return Result.Failure<int>(DomainErrors.Capital.Managed);
        }

        foreach (var transfer in children.Transfers)
        {
            if (transfer.OtherSide(capital) is { } other)
            {
                other.Balance += transfer.SourceCapitalId == capital.Id ? transfer.DestinationAmount : -transfer.Amount;
            }

            Restore(transfer);
        }

        foreach (var expense in children.Expenses)
        {
            Restore(expense);
        }

        foreach (var income in children.Incomes)
        {
            Restore(income);
        }

        foreach (var bill in children.UtilityBills)
        {
            Restore(bill);
        }

        Restore(capital);

        return Result.Success(1 + children.Expenses.Count + children.Incomes.Count + children.Transfers.Count + children.UtilityBills.Count);
    }

    private async Task<Result<int>> RestoreExpenseAsync(
        int id,
        DateTimeOffset since,
        CancellationToken cancellationToken)
    {
        var expense = await FindRestorableAsync<Expense>(id, since, cancellationToken, e => e.Capital, e => e.Category).ConfigureAwait(false);

        if (expense is null)
        {
            return Result.Failure<int>(DomainErrors.DeletedItem.NotFound);
        }

        if (DeletedItemRules.BlockedBy(expense) is { } blocked)
        {
            return Result.Failure<int>(blocked);
        }

        expense.Capital!.Balance -= expense.Amount;

        return RestoreOne(expense);
    }

    private async Task<Result<int>> RestoreIncomeAsync(
        int id,
        DateTimeOffset since,
        CancellationToken cancellationToken)
    {
        var income = await FindRestorableAsync<Income>(id, since, cancellationToken, i => i.Capital, i => i.Category).ConfigureAwait(false);

        if (income is null)
        {
            return Result.Failure<int>(DomainErrors.DeletedItem.NotFound);
        }

        if (DeletedItemRules.BlockedBy(income) is { } blocked)
        {
            return Result.Failure<int>(blocked);
        }

        income.Capital!.Balance += income.Amount;

        return RestoreOne(income);
    }

    private async Task<Result<int>> RestoreTransferAsync(
        int id,
        DateTimeOffset since,
        CancellationToken cancellationToken)
    {
        var transfer = await FindRestorableAsync<Transfer>(id, since, cancellationToken, t => t.SourceCapital, t => t.DestinationCapital).ConfigureAwait(false);

        if (transfer is null)
        {
            return Result.Failure<int>(DomainErrors.DeletedItem.NotFound);
        }

        if (DeletedItemRules.BlockedBy(transfer) is { } blocked)
        {
            return Result.Failure<int>(blocked);
        }

        transfer.SourceCapital!.Balance -= transfer.Amount;
        transfer.DestinationCapital!.Balance += transfer.DestinationAmount;

        return RestoreOne(transfer);
    }

    private async Task<Result<int>> RestoreUtilityBillAsync(
        int id,
        DateTimeOffset since,
        CancellationToken cancellationToken)
    {
        var bill = await FindRestorableAsync<UtilityBill>(id, since, cancellationToken, b => b.Capital, b => b.Category).ConfigureAwait(false);

        if (bill is null)
        {
            return Result.Failure<int>(DomainErrors.DeletedItem.NotFound);
        }

        if (DeletedItemRules.BlockedBy(bill) is { } blocked)
        {
            return Result.Failure<int>(blocked);
        }

        return RestoreOne(bill);
    }

    private async Task<Result<int>> RestoreDebtAsync(
        int id,
        DateTimeOffset since,
        CancellationToken cancellationToken)
    {
        var debt = await FindRestorableAsync<Debt>(id, since, cancellationToken, d => d.Capital).ConfigureAwait(false);

        if (debt is null)
        {
            return Result.Failure<int>(DomainErrors.DeletedItem.NotFound);
        }

        if (debt.CapitalId is not null && debt.Capital is not { IsDeleted: false })
        {
            debt.CapitalId = null;
        }

        return RestoreOne(debt);
    }

    private async Task<Result<int>> RestoreEstimationAsync(
        int id,
        DateTimeOffset since,
        CancellationToken cancellationToken)
    {
        var estimation = await FindRestorableAsync<BudgetEstimation>(id, since, cancellationToken, e => e.Capital).ConfigureAwait(false);

        if (estimation is null)
        {
            return Result.Failure<int>(DomainErrors.DeletedItem.NotFound);
        }

        if (estimation.CapitalId is not null && estimation.Capital is not { IsDeleted: false })
        {
            estimation.CapitalId = null;
        }

        return RestoreOne(estimation);
    }

    private async Task<Result<int>> RestoreGoalAsync(
        int id,
        DateTimeOffset since,
        CancellationToken cancellationToken)
    {
        var goal = await FindRestorableAsync<Goal>(id, since, cancellationToken).ConfigureAwait(false);

        return goal is null
            ? Result.Failure<int>(DomainErrors.DeletedItem.NotFound)
            : RestoreOne(goal);
    }

    private async Task<TEntity?> FindRestorableAsync<TEntity>(
        int id,
        DateTimeOffset since,
        CancellationToken cancellationToken,
        params Expression<Func<TEntity, object?>>[] includes)
        where TEntity : Entity, IAuditableEntity, ISoftDeletableEntity
    {
        var entity = await repository.GetAsync(id, user.Id, cancellationToken, includes).ConfigureAwait(false);

        return DeletedItemRules.IsRestorable(entity, since) ? entity : null;
    }

    private static Result<int> RestoreOne(ISoftDeletableEntity entity)
    {
        Restore(entity);

        return Result.Success(1);
    }

    private static void Restore(ISoftDeletableEntity entity)
        => entity.IsDeleted = false;
}
