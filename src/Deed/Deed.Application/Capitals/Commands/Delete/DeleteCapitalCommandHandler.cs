using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.Capitals.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.Capitals.Commands.Delete;

internal sealed class DeleteCapitalCommandHandler(
    ICapitalRepository repository,
    IExpenseRepository expenseRepository,
    IIncomeRepository incomeRepository,
    ITransferRepository transferRepository,
    IUtilityBillRepository utilityBillRepository,
    IUnitOfWork unitOfWork,
    IUser user)
    : ICommandHandler<DeleteCapitalCommand>
{
    public async Task<Result> Handle(
        DeleteCapitalCommand command,
        CancellationToken cancellationToken)
    {
        var capital = await repository.GetAsync(new CapitalByIdSpecification(command.Id, user.Id), cancellationToken).ConfigureAwait(false);

        if (capital is null)
        {
            return Result.Failure(DomainErrors.General.NotFound(nameof(capital)));
        }

        if (capital.IsManaged)
        {
            return Result.Failure(DomainErrors.Capital.Managed);
        }

        var counts = await repository.GetReferenceCountsAsync(capital.Id, cancellationToken).ConfigureAwait(false);

        if (counts.Total > 0)
        {
            if (!command.DeleteReferences)
            {
                return Result.Failure(DomainErrors.Capital.ReferenceExists);
            }

            var removed = await RemoveReferencesAsync(capital, cancellationToken).ConfigureAwait(false);

            if (!removed.IsSuccess)
            {
                return removed;
            }

            Log.Information("Capital {Id} deleted together with {Count} linked records", capital.Id, counts.Total);
        }

        repository.Delete(capital);

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }

    private async Task<Result> RemoveReferencesAsync(
        Capital capital,
        CancellationToken cancellationToken)
    {
        var references = await repository.GetReferencesAsync(capital.Id, cancellationToken).ConfigureAwait(false);

        if (references.Transfers.Any(t => OtherSide(capital, t)?.IsManaged == true))
        {
            return Result.Failure(DomainErrors.Capital.Managed);
        }

        foreach (var transfer in references.Transfers)
        {
            if (OtherSide(capital, transfer) is { } other)
            {
                other.Balance += transfer.SourceCapitalId == capital.Id ? -transfer.DestinationAmount : transfer.Amount;
            }

            transferRepository.Delete(transfer);
        }

        foreach (var expense in references.Expenses)
        {
            expenseRepository.Delete(expense);
        }

        foreach (var income in references.Incomes)
        {
            incomeRepository.Delete(income);
        }

        foreach (var bill in references.UtilityBills)
        {
            utilityBillRepository.Delete(bill);
        }

        foreach (var debt in references.Debts)
        {
            debt.CapitalId = null;
        }

        foreach (var estimation in references.BudgetEstimations)
        {
            estimation.CapitalId = null;
        }

        foreach (var connection in references.BankConnections)
        {
            connection.CapitalId = null;
            connection.AutoImport = false;
        }

        return Result.Success();
    }

    private static Capital? OtherSide(
        Capital capital,
        Transfer transfer)
        => transfer.SourceCapitalId == capital.Id ? transfer.DestinationCapital : transfer.SourceCapital;
}
