namespace Deed.Application.Abstractions.Settings;

public sealed class SoftDeleteSettings
{
    public int RetentionMonths { get; init; } = 6;

    public int MaxItemsPerKind { get; init; } = 300;
}
