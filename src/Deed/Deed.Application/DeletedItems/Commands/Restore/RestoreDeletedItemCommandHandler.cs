using Deed.Application.Abstractions.Messaging;
using Deed.Application.Abstractions.Settings;
using Deed.Application.Auth;
using Deed.Application.DeletedItems.Responses;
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
        var capital = await repository.GetAsync<Capital>(id, user.Id, cancellationToken).ConfigureAwait(false);

        if (!DeletedItemRules.IsRestorable(capital, since))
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

        var otherSides = children.Transfers.Select(t => OtherSide(capital, t)).OfType<Capital>().ToList();

        if (otherSides.Any(other => other.IsManaged))
        {
            return Result.Failure<int>(DomainErrors.Capital.Managed);
        }

        foreach (var transfer in children.Transfers)
        {
            if (OtherSide(capital, transfer) is { } other)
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
        var expense = await repository
            .GetAsync<Expense>(id, user.Id, cancellationToken, e => e.Capital, e => e.Category)
            .ConfigureAwait(false);

        if (!DeletedItemRules.IsRestorable(expense, since))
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
        var income = await repository
            .GetAsync<Income>(id, user.Id, cancellationToken, i => i.Capital, i => i.Category)
            .ConfigureAwait(false);

        if (!DeletedItemRules.IsRestorable(income, since))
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
        var transfer = await repository
            .GetAsync<Transfer>(id, user.Id, cancellationToken, t => t.SourceCapital, t => t.DestinationCapital)
            .ConfigureAwait(false);

        if (!DeletedItemRules.IsRestorable(transfer, since))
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
        var bill = await repository
            .GetAsync<UtilityBill>(id, user.Id, cancellationToken, b => b.Capital, b => b.Category)
            .ConfigureAwait(false);

        if (!DeletedItemRules.IsRestorable(bill, since))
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
        var debt = await repository.GetAsync<Debt>(id, user.Id, cancellationToken, d => d.Capital).ConfigureAwait(false);

        if (!DeletedItemRules.IsRestorable(debt, since))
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
        var estimation = await repository
            .GetAsync<BudgetEstimation>(id, user.Id, cancellationToken, e => e.Capital)
            .ConfigureAwait(false);

        if (!DeletedItemRules.IsRestorable(estimation, since))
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
        var goal = await repository.GetAsync<Goal>(id, user.Id, cancellationToken).ConfigureAwait(false);

        return DeletedItemRules.IsRestorable(goal, since)
            ? RestoreOne(goal)
            : Result.Failure<int>(DomainErrors.DeletedItem.NotFound);
    }

    private static Result<int> RestoreOne(ISoftDeletableEntity entity)
    {
        Restore(entity);

        return Result.Success(1);
    }

    private static void Restore(ISoftDeletableEntity entity)
        => entity.IsDeleted = false;

    private static Capital? OtherSide(
        Capital capital,
        Transfer transfer)
        => transfer.SourceCapitalId == capital.Id ? transfer.DestinationCapital : transfer.SourceCapital;
}
