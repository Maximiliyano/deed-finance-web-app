using Deed.Application.Abstractions;
using Deed.Domain.Constants;
using Deed.Domain.Errors;
using FluentValidation;

namespace Deed.Application.Incomes.Commands.ConvertToTransfer;

internal sealed class ConvertIncomeToTransferCommandValidator : AbstractValidator<ConvertIncomeToTransferCommand>
{
    public ConvertIncomeToTransferCommandValidator()
    {
        RuleFor(c => c.Id)
            .GreaterThan(0);

        RuleFor(c => c.CapitalId)
            .GreaterThan(0);

        RuleFor(c => c.OtherAmount!.Value)
            .GreaterThan(ValidationConstants.ZeroValue)
            .WithError(ValidationErrors.General.AmountMustBeGreaterThanZero)
            .When(c => c.OtherAmount.HasValue);
    }
}
