using Deed.Application.Dashboard.Responses;
using Deed.Application.Exchanges;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;

namespace Deed.Application.Dashboard;

internal static class DashboardAggregation
{
    internal static List<CategoryAmountResponse> ByCategory(
        IEnumerable<CategoryAmount> rows,
        CurrencyConverter converter,
        CurrencyType currency)
    {
        var categories = rows
            .GroupBy(r => (r.CategoryId, r.CategoryName))
            .Select(g => (g.Key.CategoryId, g.Key.CategoryName, Amount: g.Sum(r => converter.Convert(r.Total, r.Currency, currency))))
            .Where(c => c.Amount > 0)
            .ToList();

        var total = categories.Sum(c => c.Amount);

        return [.. categories
            .OrderByDescending(c => c.Amount)
            .Select(c => new CategoryAmountResponse(c.CategoryId, c.CategoryName, c.Amount, total > 0 ? c.Amount / total * 100 : 0))];
    }
}
