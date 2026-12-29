using Deed.Domain.Enums;
using FluentValidation;

namespace Deed.Application.Abstractions;

internal static class CurrencyRuleBuilderExtensions
{
    internal static IRuleBuilderOptions<T, TProperty> MustBeSupportedCurrency<T, TProperty>(this IRuleBuilder<T, TProperty> ruleBuilder)
        where TProperty : class?
        => ruleBuilder.Must(currency => Enum.TryParse<CurrencyType>(currency as string, out var parsed) && parsed != CurrencyType.None);
}
