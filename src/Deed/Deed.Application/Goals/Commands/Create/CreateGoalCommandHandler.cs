using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.Goals.Specifications;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.Goals.Commands.Create;

internal sealed class CreateGoalCommandHandler(
    IUser user,
    IGoalRepository repository,
    IUnitOfWork unitOfWork)
    : ICommandHandler<CreateGoalCommand, int>
{
    public async Task<Result<int>> Handle(
        CreateGoalCommand command,
        CancellationToken cancellationToken)
    {
        if (await user.CheckAnonymousLimitAsync(() => repository.CountAsync(new GoalsByUserSpecification(user.Id), cancellationToken)) is { } limit)
        {
            return Result.Failure<int>(limit);
        }

        var goal = command.ToEntity();

        repository.Create(goal);

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Information("Goal {Id} created", goal.Id);

        return Result.Success(goal.Id);
    }
}
