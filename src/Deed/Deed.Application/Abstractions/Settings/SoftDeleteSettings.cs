namespace Deed.Application.Abstractions.Settings;

public sealed class SoftDeleteSettings
{
    public required int RetentionMonths { get; init; }

    public required int MaxItemsPerKind { get; init; }
}
