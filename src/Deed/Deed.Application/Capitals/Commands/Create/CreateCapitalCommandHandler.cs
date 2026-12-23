using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.Capitals.Specifications;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.Capitals.Commands.Create;

internal sealed class CreateCapitalCommandHandler(
    IUser user,
    ICapitalRepository repository,
    IUnitOfWork unitOfWork)
    : ICommandHandler<CreateCapitalCommand, int>
{
    public async Task<Result<int>> Handle(
        CreateCapitalCommand command,
        CancellationToken cancellationToken)
    {
        if (await user.CheckAnonymousLimitAsync(() => repository.CountAsync(new UserCreatedCapitalsSpecification(user.Id), cancellationToken)) is { } limit)
        {
            return Result.Failure<int>(limit);
        }

        var capital = command.ToEntity();

        repository.Create(capital);

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Information("Capital - {0} created", capital.Id);

        return Result.Success(capital.Id);
    }
}
