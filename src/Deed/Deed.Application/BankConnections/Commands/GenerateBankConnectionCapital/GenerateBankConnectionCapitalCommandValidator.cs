using FluentValidation;

namespace Deed.Application.BankConnections.Commands.GenerateBankConnectionCapital;

internal sealed class GenerateBankConnectionCapitalCommandValidator : AbstractValidator<GenerateBankConnectionCapitalCommand>
{
    public GenerateBankConnectionCapitalCommandValidator()
    {
        RuleFor(c => c.Id)
            .GreaterThan(0);
    }
}
