using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.BankContacts.Commands.Create;

internal sealed class CreateBankContactCommandHandler(
    IUser user,
    IBankContactRepository repository,
    IUnitOfWork unitOfWork)
    : ICommandHandler<CreateBankContactCommand, int>
{
    public async Task<Result<int>> Handle(
        CreateBankContactCommand command,
        CancellationToken cancellationToken)
    {
        command.Identifiers.TryNormalize(out var identifiers);

        var existing = await repository.GetByUserAsync(user.Id, cancellationToken).ConfigureAwait(false);

        if (command.IsOwn && existing.Any(c => c.IsOwn))
        {
            return Result.Failure<int>(DomainErrors.BankContact.OwnAlreadyExists);
        }

        if (existing.SelectMany(c => c.Identifiers).Any(i => identifiers.Contains((i.Type, i.Value))))
        {
            return Result.Failure<int>(DomainErrors.BankContact.IdentifierTaken);
        }

        var contact = new BankContact
        {
            Name = command.Name.Trim(),
            Kind = Enum.Parse<BankContactKind>(command.Kind, true),
            IsOwn = command.IsOwn,
            Identifiers = [.. identifiers.Select(i => new BankContactIdentifier { Type = i.Type, Value = i.Value, CreatedBy = user.Id })]
        };

        repository.Create(contact);

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Information("Bank contact {Id} created", contact.Id);

        return Result.Success(contact.Id);
    }
}
