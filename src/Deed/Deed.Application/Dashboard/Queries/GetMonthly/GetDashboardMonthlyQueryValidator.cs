using Deed.Application.Abstractions;
using FluentValidation;

namespace Deed.Application.Dashboard.Queries.GetMonthly;

internal sealed class GetDashboardMonthlyQueryValidator : AbstractValidator<GetDashboardMonthlyQuery>
{
    private const int MaxDays = 400;

    public GetDashboardMonthlyQueryValidator()
    {
        RuleFor(q => q.Currency)
            .MustBeSupportedCurrency()
            .When(q => q.Currency is not null);

        RuleFor(q => q.PeriodEnd)
            .GreaterThan(q => q.PeriodStart);

        RuleFor(q => q.PeriodEnd)
            .Must((query, end) => end - query.PeriodStart <= TimeSpan.FromDays(MaxDays))
            .When(q => q.PeriodEnd > q.PeriodStart);
    }
}
