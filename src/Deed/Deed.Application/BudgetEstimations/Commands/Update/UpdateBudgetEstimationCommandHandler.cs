using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.BudgetEstimations.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.BudgetEstimations.Commands.Update;

internal sealed class UpdateBudgetEstimationCommandHandler(
    IBudgetEstimationRepository repository,
    IUnitOfWork unitOfWork,
    IUser user)
    : ICommandHandler<UpdateBudgetEstimationCommand>
{
    public async Task<Result> Handle(
        UpdateBudgetEstimationCommand command,
        CancellationToken cancellationToken)
    {
        var estimation = await repository
            .GetAsync(new BudgetEstimationByIdSpecification(command.Id, user.Id), cancellationToken)
            .ConfigureAwait(false);

        if (estimation is null)
        {
            return Result.Failure(DomainErrors.General.NotFound("budget estimation"));
        }

        if (HasNoChanges(command, estimation))
        {
            return Result.Success();
        }

        estimation.ApplyUpdate(command);

        repository.Update(estimation);

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Information("BudgetEstimation {Id} updated", command.Id);

        return Result.Success();
    }

    private static bool HasNoChanges(
        UpdateBudgetEstimationCommand command,
        BudgetEstimation estimation) =>
        estimation.Description == command.Description.Trim() &&
        estimation.BudgetAmount == command.BudgetAmount &&
        estimation.BudgetCurrency == Enum.Parse<CurrencyType>(command.BudgetCurrency) &&
        estimation.CapitalId == command.CapitalId &&
        estimation.IsCompleted == command.IsCompleted &&
        (command.PlannedFor is null || estimation.PlannedFor == command.PlannedFor) &&
        (command.RepeatMonthly is null || estimation.RepeatMonthly == command.RepeatMonthly) &&
        estimation.IsCancelled == command.ResolveCancelled(estimation.IsCancelled);
}
