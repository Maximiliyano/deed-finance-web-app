using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.Capitals;
using Deed.Application.Capitals.Specifications;
using Deed.Application.Expenses.Specifications;
using Deed.Application.Tags;
using Deed.Domain.Entities;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.Expenses.Commands.Create;

internal sealed class CreateExpenseCommandHandler(
    IUser user,
    ICapitalRepository capitalRepository,
    IExpenseRepository expenseRepository,
    ITagRepository tagRepository,
    IUnitOfWork unitOfWork)
    : ICommandHandler<CreateExpenseCommand, int>
{
    public async Task<Result<int>> Handle(
        CreateExpenseCommand command,
        CancellationToken cancellationToken)
    {
        if (await user.CheckAnonymousLimitAsync(() => expenseRepository.CountAsync(new ExpenseByQueriesSpecification(user.Id), cancellationToken)) is { } limit)
        {
            return Result.Failure<int>(limit);
        }

        var capital = await capitalRepository.GetAsync(new CapitalByIdSpecification(command.CapitalId, user.Id), cancellationToken).ConfigureAwait(false);

        if (capital is null)
        {
            return Result.Failure<int>(DomainErrors.General.NotFound(nameof(capital)));
        }

        if (capital.GetSpendingBlock() is { } block)
        {
            return Result.Failure<int>(block);
        }

        var expense = command.ToEntity();

        await TagLinkSynchronizer
            .SyncAsync(expense.Tags, TagLinkSynchronizer.Normalize(command.TagNames ?? []), tagRepository, tag => new ExpenseTag { Expense = expense, Tag = tag }, cancellationToken)
            .ConfigureAwait(false);

        capital.Balance -= expense.Amount;

        capitalRepository.Update(capital);

        expenseRepository.Create(expense);

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Information("Expense {Id} successfully created", expense.Id);

        return Result.Success(expense.Id);
    }
}
