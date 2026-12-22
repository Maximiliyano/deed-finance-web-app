using Deed.Domain.Enums;
using FluentValidation;

namespace Deed.Application.Dashboard.Queries.GetMonthly;

internal sealed class GetDashboardMonthlyQueryValidator : AbstractValidator<GetDashboardMonthlyQuery>
{
    private const int MaxDays = 400;

    public GetDashboardMonthlyQueryValidator()
    {
        RuleFor(q => q.Currency)
            .Must(currency => Enum.TryParse<CurrencyType>(currency, out var parsed) && parsed != CurrencyType.None)
            .When(q => q.Currency is not null);

        RuleFor(q => q.PeriodEnd)
            .GreaterThan(q => q.PeriodStart);

        RuleFor(q => q.PeriodEnd)
            .Must((query, end) => end - query.PeriodStart <= TimeSpan.FromDays(MaxDays))
            .When(q => q.PeriodEnd > q.PeriodStart);
    }
}
