using Deed.Application.Abstractions;
using Deed.Domain.Constants;
using Deed.Domain.Errors;
using FluentValidation;

namespace Deed.Application.Expenses.Commands.ConvertToTransfer;

internal sealed class ConvertExpenseToTransferCommandValidator : AbstractValidator<ConvertExpenseToTransferCommand>
{
    public ConvertExpenseToTransferCommandValidator()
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
