using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.BudgetEstimations.Specifications;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.BudgetEstimations.Commands.Create;

internal sealed class CreateBudgetEstimationCommandHandler(
    IUser user,
    IBudgetEstimationRepository repository,
    IUnitOfWork unitOfWork)
    : ICommandHandler<CreateBudgetEstimationCommand, int>
{
    private const int FarFutureYear = 3000;

    private static readonly DateTime AllTimeEnd = new(FarFutureYear, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public async Task<Result<int>> Handle(
        CreateBudgetEstimationCommand command,
        CancellationToken cancellationToken)
    {
        if (!user.IsAuthenticated)
        {
            var count = await repository.CountAsync(
                new BudgetEstimationsByUserSpecification(DateTime.UnixEpoch, AllTimeEnd, user.Id, false), cancellationToken).ConfigureAwait(false);

            if (count >= AuthConstants.EntityLimit)
            {
                return Result.Failure<int>(DomainErrors.Anonymous.LimitReached);
            }
        }

        var estimation = command.ToEntity();

        repository.Create(estimation);

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Information("BudgetEstimation {Id} created", estimation.Id);

        return Result.Success(estimation.Id);
    }
}
