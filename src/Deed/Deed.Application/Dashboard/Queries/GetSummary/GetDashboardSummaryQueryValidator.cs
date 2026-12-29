using Deed.Application.Abstractions;
using FluentValidation;

namespace Deed.Application.Dashboard.Queries.GetSummary;

internal sealed class GetDashboardSummaryQueryValidator : AbstractValidator<GetDashboardSummaryQuery>
{
    public GetDashboardSummaryQueryValidator()
    {
        RuleFor(q => q.Currency)
            .MustBeSupportedCurrency()
            .When(q => q.Currency is not null);

        RuleFor(q => q.PeriodEnd)
            .GreaterThan(q => q.PeriodStart)
            .When(q => q.PeriodStart.HasValue && q.PeriodEnd.HasValue);
    }
}
