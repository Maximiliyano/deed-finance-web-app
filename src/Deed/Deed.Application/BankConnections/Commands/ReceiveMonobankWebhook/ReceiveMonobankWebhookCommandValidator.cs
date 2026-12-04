using FluentValidation;

namespace Deed.Application.BankConnections.Commands.ReceiveMonobankWebhook;

internal sealed class ReceiveMonobankWebhookCommandValidator : AbstractValidator<ReceiveMonobankWebhookCommand>
{
    public ReceiveMonobankWebhookCommandValidator()
    {
        RuleFor(c => c.Key)
            .NotEmpty()
            .MaximumLength(64);
    }
}
