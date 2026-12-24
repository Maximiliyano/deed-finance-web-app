using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Results;

namespace Deed.Application.Exchanges;

internal static class ExchangeRateProviderExtensions
{
    internal static async Task<CurrencyConverter> GetConverterAsync(
        this IExchangeRateProvider provider,
        CancellationToken cancellationToken)
        => new(await provider.GetLatestAsync(cancellationToken).ConfigureAwait(false));

    internal static async Task<Result<decimal>> ConvertAsync(
        this IExchangeRateProvider provider,
        decimal amount,
        CurrencyType from,
        CurrencyType to,
        CancellationToken cancellationToken)
    {
        if (from == to)
        {
            return Result.Success(amount);
        }

        var converter = await provider.GetConverterAsync(cancellationToken).ConfigureAwait(false);

        return converter.TryConvert(amount, from, to, out var converted)
            ? Result.Success(Math.Round(converted, 2, MidpointRounding.AwayFromZero))
            : Result.Failure<decimal>(DomainErrors.Exchange.RateNotFound);
    }
}
