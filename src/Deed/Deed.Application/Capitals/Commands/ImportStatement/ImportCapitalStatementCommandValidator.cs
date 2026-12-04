using Deed.Application.Statements;
using Deed.Domain.Errors;
using FluentValidation;

namespace Deed.Application.Capitals.Commands.ImportStatement;

internal sealed class ImportCapitalStatementCommandValidator : AbstractValidator<ImportCapitalStatementCommand>
{
    public ImportCapitalStatementCommandValidator()
    {
        RuleFor(c => c.CapitalId)
            .GreaterThan(0);

        RuleFor(c => c.Content)
            .NotEmpty();

        RuleFor(c => c.Content.Length)
            .LessThanOrEqualTo(StatementLimits.MaxFileBytes)
            .When(c => c.Content is not null)
            .WithMessage(DomainErrors.Statement.TooLarge.Message);

        RuleFor(c => c.BalanceMode)
            .IsInEnum();

        RuleFor(c => c.IncomeCategoryId)
            .GreaterThan(0)
            .When(c => c.IncomeCategoryId is not null);

        RuleFor(c => c.ExpenseCategoryId)
            .GreaterThan(0)
            .When(c => c.ExpenseCategoryId is not null);
    }
}
