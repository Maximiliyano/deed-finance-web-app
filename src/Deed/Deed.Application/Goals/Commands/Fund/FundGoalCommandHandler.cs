using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.Capitals.Specifications;
using Deed.Application.Goals.Specifications;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.Goals.Commands.Fund;

internal sealed class FundGoalCommandHandler(
    IGoalRepository goalRepository,
    ICapitalRepository capitalRepository,
    IUnitOfWork unitOfWork,
    IUser user)
    : ICommandHandler<FundGoalCommand>
{
    public async Task<Result> Handle(
        FundGoalCommand command,
        CancellationToken cancellationToken)
    {
        var goal = await goalRepository
            .GetAsync(new GoalByIdSpecification(command.GoalId, user.Id), cancellationToken)
            .ConfigureAwait(false);

        if (goal is null)
        {
            return Result.Failure(DomainErrors.General.NotFound("goal"));
        }

        var capital = await capitalRepository
            .GetAsync(new CapitalByIdSpecification(command.CapitalId, user.Id), cancellationToken)
            .ConfigureAwait(false);

        if (capital is null)
        {
            return Result.Failure(DomainErrors.General.NotFound("capital"));
        }

        if (capital.IsManaged)
        {
            return Result.Failure(DomainErrors.Capital.Managed);
        }

        if (capital.OnlyForSavings)
        {
            return Result.Failure(DomainErrors.Capital.ForSavingsOnly);
        }

        capital.Balance -= command.Amount;
        goal.CurrentAmount += command.GoalAmount;

        capitalRepository.Update(capital);
        goalRepository.Update(goal);

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Information("Goal {Id} funded with {GoalAmount} from capital {Capital} ({Amount})",
            goal.Id, command.GoalAmount, command.CapitalId, command.Amount);

        return Result.Success();
    }
}
