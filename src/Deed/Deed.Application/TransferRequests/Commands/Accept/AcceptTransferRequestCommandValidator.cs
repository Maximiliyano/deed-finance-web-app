using FluentValidation;

namespace Deed.Application.TransferRequests.Commands.Accept;

internal sealed class AcceptTransferRequestCommandValidator : AbstractValidator<AcceptTransferRequestCommand>
{
    public AcceptTransferRequestCommandValidator()
    {
        RuleFor(c => c.Id)
            .GreaterThan(0);

        RuleFor(c => c.CapitalId)
            .GreaterThan(0);
    }
}
