using Deed.Application.Abstractions;
using Deed.Domain.Constants;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using FluentValidation;

namespace Deed.Application.BudgetEstimations.Commands.Update;

internal sealed class UpdateBudgetEstimationCommandValidator : AbstractValidator<UpdateBudgetEstimationCommand>
{
    public UpdateBudgetEstimationCommandValidator()
    {
        RuleFor(c => c.Description)
            .NotEmpty()
            .MaximumLength(64);

        RuleFor(c => c.BudgetAmount)
            .GreaterThanOrEqualTo(ValidationConstants.ZeroValue);

        RuleFor(c => c.BudgetCurrency)
            .Must(c => Enum.TryParse<CurrencyType>(c, out var pc) && !pc.Equals(CurrencyType.None))
            .WithError(DomainErrors.General.InvalidCurrency);

        RuleFor(c => c)
            .Must(c => !(c.IsCompleted && c.IsCancelled == true))
            .WithError(DomainErrors.BudgetEstimation.CompletedAndCancelled);
    }
}
