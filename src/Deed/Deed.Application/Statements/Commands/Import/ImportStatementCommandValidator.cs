using Deed.Domain.Constants;
using Deed.Domain.Errors;
using FluentValidation;

namespace Deed.Application.Statements.Commands.Import;

internal sealed class ImportStatementCommandValidator : AbstractValidator<ImportStatementCommand>
{
    public ImportStatementCommandValidator()
    {
        RuleFor(c => c.Content)
            .NotEmpty();

        RuleFor(c => c.Content.Length)
            .LessThanOrEqualTo(StatementLimits.MaxFileBytes)
            .When(c => c.Content is not null)
            .WithMessage(DomainErrors.Statement.TooLarge.Message);

        RuleFor(c => c.IncomeCategoryId)
            .GreaterThan(0)
            .When(c => c.IncomeCategoryId is not null);

        RuleFor(c => c.ExpenseCategoryId)
            .GreaterThan(0)
            .When(c => c.ExpenseCategoryId is not null);

        RuleFor(c => c.Targets)
            .Must(targets => targets.Select(t => t.Card.Trim().ToUpperInvariant()).Distinct().Count() == targets.Count)
            .WithMessage(DomainErrors.Statement.InvalidTargets.Message);

        RuleForEach(c => c.Targets).ChildRules(target =>
        {
            target.RuleFor(t => t.Card)
                .NotEmpty()
                .MaximumLength(128);

            target.RuleFor(t => t)
                .Must(HasExactlyOneDestination)
                .WithMessage(DomainErrors.Statement.InvalidTargets.Message);

            target.RuleFor(t => t.NewCapitalName)
                .MaximumLength(ValidationConstants.MaxLengthName)
                .When(t => t.NewCapitalName is not null);

            target.RuleFor(t => t.BalanceMode)
                .IsInEnum();
        });
    }

    private static bool HasExactlyOneDestination(StatementCardTarget target)
    {
        var existing = target.CapitalId is > 0;
        var created = !string.IsNullOrWhiteSpace(target.NewCapitalName);

        return existing != created;
    }
}
