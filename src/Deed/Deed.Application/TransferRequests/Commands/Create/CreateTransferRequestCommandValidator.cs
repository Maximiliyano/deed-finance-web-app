using Deed.Application.Abstractions;
using Deed.Domain.Constants;
using Deed.Domain.Errors;
using FluentValidation;

namespace Deed.Application.TransferRequests.Commands.Create;

internal sealed class CreateTransferRequestCommandValidator : AbstractValidator<CreateTransferRequestCommand>
{
    internal const int MaxNoteLength = ValidationConstants.MaxLengthPurpose;

    public CreateTransferRequestCommandValidator()
    {
        RuleFor(c => c.RecipientUserId)
            .NotEmpty()
            .MaximumLength(256);

        RuleFor(c => c.SourceCapitalId)
            .GreaterThan(0);

        RuleFor(c => c.Amount)
            .GreaterThan(ValidationConstants.ZeroValue)
            .WithError(ValidationErrors.General.AmountMustBeGreaterThanZero);

        RuleFor(c => c.Note)
            .MaximumLength(MaxNoteLength)
            .WithMessage($"The note must be at most {MaxNoteLength} characters.");
    }
}
