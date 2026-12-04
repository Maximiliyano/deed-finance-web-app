namespace Deed.Application.Abstractions.Settings;

public sealed class MemoryCacheSettings
{
    public required int ExchangesTimespanInHours { get; init; }

    public required int CategoriesTimespanInHours { get; init; }
}
