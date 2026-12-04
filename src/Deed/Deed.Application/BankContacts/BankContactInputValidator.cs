using Deed.Application.Abstractions;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using FluentValidation;

namespace Deed.Application.BankContacts;

internal abstract class BankContactInputValidator<T> : AbstractValidator<T>
    where T : IBankContactInput
{
    private const int MaxIdentifiers = 20;

    protected BankContactInputValidator()
    {
        RuleFor(c => c.Name)
            .NotEmpty()
            .MaximumLength(128);

        RuleFor(c => c.Kind)
            .Must(k => Enum.TryParse<BankContactKind>(k, true, out _))
            .WithError(ValidationErrors.General.InvalidDirection);

        RuleFor(c => c.Identifiers)
            .NotNull()
            .Must(i => i is { Count: > 0 and <= MaxIdentifiers } && i.TryNormalize(out _))
            .WithError(DomainErrors.BankContact.InvalidIdentifier);
    }
}
