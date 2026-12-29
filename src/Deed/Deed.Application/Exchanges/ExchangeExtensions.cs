using Deed.Application.Exchanges.Responses;
using Deed.Domain.Entities;

namespace Deed.Application.Exchanges;

internal static class ExchangeExtensions
{
    internal static ExchangeResponse ToResponse(this Exchange exchange)
        => new(
            exchange.TargetCurrencyCode,
            exchange.NationalCurrencyCode,
            exchange.Buy,
            exchange.Sale,
            exchange.UpdatedAt ?? exchange.CreatedAt);

    internal static IEnumerable<ExchangeResponse> ToResponses(this IEnumerable<Exchange> exchanges)
        => exchanges.Select(e => e.ToResponse());
}
