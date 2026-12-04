using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;

namespace Deed.Application.BankRules.Commands.Delete;

internal sealed class DeleteBankRuleCommandHandler(
    IUser user,
    IBankRuleRepository repository,
    IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteBankRuleCommand>
{
    public async Task<Result> Handle(
        DeleteBankRuleCommand command,
        CancellationToken cancellationToken)
    {
        var rule = await repository.GetAsync(command.Id, user.Id, cancellationToken).ConfigureAwait(false);

        if (rule is null)
        {
            return Result.Failure(DomainErrors.General.NotFound("rule"));
        }

        repository.Delete(rule);

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}
