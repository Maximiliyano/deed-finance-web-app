using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;

namespace Deed.Application.BankContacts.Commands.Delete;

internal sealed class DeleteBankContactCommandHandler(
    IUser user,
    IBankContactRepository repository,
    IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteBankContactCommand>
{
    public async Task<Result> Handle(
        DeleteBankContactCommand command,
        CancellationToken cancellationToken)
    {
        var contact = await repository.GetAsync(command.Id, user.Id, cancellationToken).ConfigureAwait(false);

        if (contact is null)
        {
            return Result.Failure(DomainErrors.General.NotFound("contact"));
        }

        repository.Delete(contact);

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}
