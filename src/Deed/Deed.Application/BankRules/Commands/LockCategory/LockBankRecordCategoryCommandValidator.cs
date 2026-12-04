using FluentValidation;

namespace Deed.Application.BankRules.Commands.LockCategory;

internal sealed class LockBankRecordCategoryCommandValidator : AbstractValidator<LockBankRecordCategoryCommand>
{
    public LockBankRecordCategoryCommandValidator()
    {
        RuleFor(c => c)
            .Must(c => c.ExpenseId.HasValue != c.IncomeId.HasValue)
            .WithMessage("Provide either an expense or an income.");

        RuleFor(c => c.ExpenseId)
            .GreaterThan(0)
            .When(c => c.ExpenseId.HasValue);

        RuleFor(c => c.IncomeId)
            .GreaterThan(0)
            .When(c => c.IncomeId.HasValue);

        RuleFor(c => c.CategoryId)
            .GreaterThan(0);

        RuleFor(c => c.Text)
            .NotEmpty()
            .MaximumLength(128);
    }
}
