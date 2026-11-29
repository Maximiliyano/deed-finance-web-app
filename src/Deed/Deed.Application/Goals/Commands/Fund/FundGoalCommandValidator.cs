using Deed.Application.Abstractions;
using Deed.Domain.Constants;
using Deed.Domain.Errors;
using FluentValidation;

namespace Deed.Application.Goals.Commands.Fund;

internal sealed class FundGoalCommandValidator : AbstractValidator<FundGoalCommand>
{
    public FundGoalCommandValidator()
    {
        RuleFor(c => c.GoalId)
            .GreaterThan(0);

        RuleFor(c => c.CapitalId)
            .GreaterThan(0);

        RuleFor(c => c.Amount)
            .GreaterThan(ValidationConstants.ZeroValue)
            .WithError(ValidationErrors.General.AmountMustBeGreaterThanZero);

        RuleFor(c => c.GoalAmount)
            .GreaterThan(ValidationConstants.ZeroValue)
            .WithError(ValidationErrors.General.AmountMustBeGreaterThanZero);
    }
}
