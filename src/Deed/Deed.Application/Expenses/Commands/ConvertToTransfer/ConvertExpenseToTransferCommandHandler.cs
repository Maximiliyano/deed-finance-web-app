using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.BankNotifications.Import;
using Deed.Application.Expenses.Specifications;
using Deed.Application.Transfers;
using Deed.Application.Transfers.Specifications;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.Expenses.Commands.ConvertToTransfer;

internal sealed class ConvertExpenseToTransferCommandHandler(
    IUser user,
    IExpenseRepository expenseRepository,
    ICapitalRepository capitalRepository,
    ITransferRepository transferRepository,
    IUnitOfWork unitOfWork)
    : ICommandHandler<ConvertExpenseToTransferCommand, int>
{
    public async Task<Result<int>> Handle(
        ConvertExpenseToTransferCommand command,
        CancellationToken cancellationToken)
    {
        if (await user.CheckAnonymousLimitAsync(() => transferRepository.CountAsync(new TransfersByUserSpecification(user.Id), cancellationToken)) is { } limit)
        {
            return Result.Failure<int>(limit);
        }

        var expense = await expenseRepository
            .GetAsync(new ExpenseByIdSpecification(command.Id, user.Id), cancellationToken)
            .ConfigureAwait(false);

        if (expense is null)
        {
            return Result.Failure<int>(DomainErrors.General.NotFound(nameof(expense)));
        }

        if (expense.UtilityBillId is not null)
        {
            return Result.Failure<int>(DomainErrors.HttpClient.InvalidOperation);
        }

        var rowCapital = await capitalRepository.GetTrackedAsync(expense.CapitalId, user.Id, cancellationToken).ConfigureAwait(false);

        if (rowCapital is null)
        {
            return Result.Failure<int>(DomainErrors.General.NotFound("capital"));
        }

        var other = await capitalRepository.GetTrackedAsync(command.CapitalId, user.Id, cancellationToken).ConfigureAwait(false);

        if (other is null)
        {
            return Result.Failure<int>(DomainErrors.General.NotFound("capital"));
        }

        var built = RowTransferConversion.Apply(
            rowCapital,
            other,
            expense.Amount,
            command.OtherAmount,
            true,
            command.KeepBalances,
            expense.BankExternalId);

        if (!built.IsSuccess)
        {
            return Result.Failure<int>(built.Errors);
        }

        expenseRepository.Delete(expense);
        transferRepository.Create(built.Value);

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Information(
            "Expense {ExpenseId} converted to transfer {TransferId} to capital {Capital} (keep balances: {Keep})",
            expense.Id,
            built.Value.Id,
            other.Id,
            command.KeepBalances);

        return Result.Success(built.Value.Id);
    }
}
