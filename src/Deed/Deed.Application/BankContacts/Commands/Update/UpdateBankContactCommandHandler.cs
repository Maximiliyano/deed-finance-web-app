using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.BankContacts.Commands.Update;

internal sealed class UpdateBankContactCommandHandler(
    IUser user,
    IBankContactRepository repository,
    IUnitOfWork unitOfWork)
    : ICommandHandler<UpdateBankContactCommand>
{
    public async Task<Result> Handle(
        UpdateBankContactCommand command,
        CancellationToken cancellationToken)
    {
        var contacts = await repository.GetByUserAsync(user.Id, cancellationToken).ConfigureAwait(false);
        var contact = contacts.FirstOrDefault(c => c.Id == command.Id);

        if (contact is null)
        {
            return Result.Failure(DomainErrors.General.NotFound("contact"));
        }

        command.Identifiers.TryNormalize(out var identifiers);

        if (HasNoChanges(command, contact, identifiers))
        {
            return Result.Success();
        }

        if (contacts.Where(c => c.Id != contact.Id).SelectMany(c => c.Identifiers).Any(i => identifiers.Contains((i.Type, i.Value))))
        {
            return Result.Failure(DomainErrors.BankContact.IdentifierTaken);
        }

        contact.Name = command.Name.Trim();
        contact.Kind = Enum.Parse<BankContactKind>(command.Kind, true);

        contact.Identifiers.RemoveAll(i => !identifiers.Contains((i.Type, i.Value)));

        foreach (var (type, value) in identifiers.Where(n => !contact.Identifiers.Any(i => i.Type == n.Type && i.Value == n.Value)))
        {
            contact.Identifiers.Add(new BankContactIdentifier { Type = type, Value = value, CreatedBy = user.Id });
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Information("Bank contact {Id} updated", contact.Id);

        return Result.Success();
    }

    private static bool HasNoChanges(
        UpdateBankContactCommand command,
        BankContact contact,
        List<(BankContactIdentifierType Type, string Value)> identifiers)
        => command.Name.Trim() == contact.Name
            && Enum.Parse<BankContactKind>(command.Kind, true) == contact.Kind
            && identifiers.Count == contact.Identifiers.Count
            && identifiers.All(n => contact.Identifiers.Any(i => i.Type == n.Type && i.Value == n.Value));
}
