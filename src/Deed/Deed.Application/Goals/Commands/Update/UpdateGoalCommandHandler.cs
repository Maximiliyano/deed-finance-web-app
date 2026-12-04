using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.Goals.Planning;
using Deed.Application.Goals.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.Goals.Commands.Update;

internal sealed class UpdateGoalCommandHandler(
    IGoalRepository repository,
    IGoalEstimationRecalculator recalculator,
    IUnitOfWork unitOfWork,
    IUser user)
    : ICommandHandler<UpdateGoalCommand>
{
    public async Task<Result> Handle(
        UpdateGoalCommand command,
        CancellationToken cancellationToken)
    {
        var goal = await repository
            .GetAsync(new GoalByIdSpecification(command.Id, user.Id), cancellationToken)
            .ConfigureAwait(false);

        if (goal is null)
        {
            return Result.Failure(DomainErrors.General.NotFound("goal"));
        }

        if (HasNoChanges(command, goal))
        {
            return Result.Success();
        }

        var plan = PlanChanged(command, goal);

        goal.Title = command.Title.Trim();
        goal.TargetAmount = command.TargetAmount;
        goal.Currency = Enum.Parse<CurrencyType>(command.Currency);
        goal.CurrentAmount = command.CurrentAmount;
        goal.Deadline = command.Deadline;
        goal.Note = NormalizeNote(command.Note);
        goal.IsCompleted = command.IsCompleted;

        repository.Update(goal);

        if (plan)
        {
            await recalculator.RecalculateAsync(goal, user.Id, cancellationToken).ConfigureAwait(false);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Information("Goal {Id} updated", command.Id);

        return Result.Success();
    }

    private static bool PlanChanged(
        UpdateGoalCommand command,
        Goal goal) =>
        goal.TargetAmount != command.TargetAmount ||
        goal.Currency != Enum.Parse<CurrencyType>(command.Currency) ||
        goal.CurrentAmount != command.CurrentAmount ||
        goal.Deadline != command.Deadline;

    private static bool HasNoChanges(
        UpdateGoalCommand command,
        Goal goal) =>
        goal.Title == command.Title.Trim() &&
        goal.TargetAmount == command.TargetAmount &&
        goal.Currency == Enum.Parse<CurrencyType>(command.Currency) &&
        goal.CurrentAmount == command.CurrentAmount &&
        goal.Deadline == command.Deadline &&
        goal.Note == NormalizeNote(command.Note) &&
        goal.IsCompleted == command.IsCompleted;

    private static string? NormalizeNote(string? note) => string.IsNullOrWhiteSpace(note) ? null : note.Trim();
}
