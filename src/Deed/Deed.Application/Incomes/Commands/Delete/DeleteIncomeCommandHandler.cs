using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.Incomes.Specifications;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.Incomes.Commands.Delete;

internal sealed class DeleteIncomeCommandHandler(
    IIncomeRepository incomeRepository,
    ICapitalRepository capitalRepository,
    IUnitOfWork unitOfWork,
    IUser user)
    : ICommandHandler<DeleteIncomeCommand>
{
    public async Task<Result> Handle(
        DeleteIncomeCommand command,
        CancellationToken cancellationToken)
    {
        var income = await incomeRepository.GetAsync(new IncomeByIdSpecification(command.Id, user.Id, includeCapital: true), cancellationToken).ConfigureAwait(false);

        if (income is null || income.Capital is null)
        {
            return Result.Failure(DomainErrors.General.NotFound(nameof(income)));
        }

        if (income.Capital.IsManaged)
        {
            return Result.Failure(DomainErrors.Capital.Managed);
        }

        income.Capital.Balance -= income.Amount;

        capitalRepository.Update(income.Capital);

        incomeRepository.Delete(income);

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Information("Income {Id} deleted", income.Id);

        return Result.Success();
    }
}
