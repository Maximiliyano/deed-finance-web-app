using Deed.Application.Abstractions;
using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.Dashboard.Responses;
using Deed.Application.Exchanges;
using Deed.Application.UserSettings;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;
using Deed.Domain.Results;

namespace Deed.Application.Dashboard.Queries.GetMonthly;

internal sealed class GetDashboardMonthlyQueryHandler(
    IUser user,
    IExpenseRepository expenseRepository,
    IIncomeRepository incomeRepository,
    IUserSettingsRepository userSettingsRepository,
    IExchangeRateProvider exchangeRateProvider)
    : IQueryHandler<GetDashboardMonthlyQuery, DashboardMonthlyResponse>
{
    private const CurrencyType DefaultCurrency = CurrencyType.UAH;

    public async Task<Result<DashboardMonthlyResponse>> Handle(
        GetDashboardMonthlyQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(user.Id);

        var settings = await userSettingsRepository.GetAsync(user.Id, cancellationToken).ConfigureAwait(false);
        var currency = ResolveCurrency(query.Currency, settings);
        var zone = UserTimeZone.Resolve(settings?.TimeZoneId);
        var converter = new CurrencyConverter(await exchangeRateProvider.GetLatestAsync(cancellationToken).ConfigureAwait(false));

        var capitalIds = query.CapitalIds is { Count: > 0 } ? query.CapitalIds : null;
        var periodStart = query.PeriodStart.ToUtcOffset();
        var periodEnd = query.PeriodEnd.ToUtcOffset();

        var incomes = await incomeRepository
            .GetCategoryPointsAsync(user.Id, capitalIds, periodStart, periodEnd, cancellationToken)
            .ConfigureAwait(false);

        var expenses = await expenseRepository
            .GetCategoryPointsAsync(user.Id, capitalIds, periodStart, periodEnd, cancellationToken)
            .ConfigureAwait(false);

        var incomesByMonth = GroupByMonth(incomes, zone);
        var expensesByMonth = GroupByMonth(expenses, zone);

        var months = MonthsOf(periodStart, periodEnd, zone)
            .Select(month => ToMonth(month, incomesByMonth, expensesByMonth, converter, currency))
            .ToList();

        return Result.Success(new DashboardMonthlyResponse(currency.ToString(), months));
    }

    private static DashboardMonthResponse ToMonth(
        (int Year, int Month) month,
        Dictionary<(int Year, int Month), List<CategoryAmount>> incomesByMonth,
        Dictionary<(int Year, int Month), List<CategoryAmount>> expensesByMonth,
        CurrencyConverter converter,
        CurrencyType currency)
    {
        var incomes = incomesByMonth.GetValueOrDefault(month) ?? [];
        var expenses = expensesByMonth.GetValueOrDefault(month) ?? [];

        return new DashboardMonthResponse(
            month.Year,
            month.Month,
            incomes.Sum(i => converter.Convert(i.Total, i.Currency, currency)),
            expenses.Sum(e => converter.Convert(e.Total, e.Currency, currency)),
            DashboardAggregation.ByCategory(incomes, converter, currency),
            DashboardAggregation.ByCategory(expenses, converter, currency));
    }

    private static Dictionary<(int Year, int Month), List<CategoryAmount>> GroupByMonth(
        IReadOnlyList<CategoryPoint> points,
        TimeZoneInfo zone)
        => points
            .GroupBy(p =>
            {
                var local = TimeZoneInfo.ConvertTime(p.PaymentDate, zone);

                return (local.Year, local.Month);
            })
            .ToDictionary(
                g => g.Key,
                g => g
                    .GroupBy(p => (p.CategoryId, p.CategoryName, p.Currency))
                    .Select(c => new CategoryAmount(c.Key.CategoryId, c.Key.CategoryName, c.Key.Currency, c.Sum(p => p.Amount)))
                    .ToList());

    private static List<(int Year, int Month)> MonthsOf(
        DateTimeOffset periodStart,
        DateTimeOffset periodEnd,
        TimeZoneInfo zone)
    {
        var first = TimeZoneInfo.ConvertTime(periodStart, zone);
        var last = TimeZoneInfo.ConvertTime(periodEnd.AddTicks(-1), zone);
        var months = new List<(int Year, int Month)>();

        for (var cursor = new DateOnly(first.Year, first.Month, 1); cursor <= new DateOnly(last.Year, last.Month, 1); cursor = cursor.AddMonths(1))
        {
            months.Add((cursor.Year, cursor.Month));
        }

        return months;
    }

    private static CurrencyType ResolveCurrency(
        string? requested,
        Deed.Domain.Entities.UserSettings? settings)
    {
        if (requested is not null)
        {
            return Enum.Parse<CurrencyType>(requested);
        }

        return settings is null || settings.Currency == CurrencyType.None ? DefaultCurrency : settings.Currency;
    }
}
