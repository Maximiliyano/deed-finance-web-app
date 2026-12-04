namespace Deed.Application.Abstractions.Settings;

public sealed class MonobankWebhookSettings
{
    public string? PublicBaseUrl { get; init; }

    public required int FallbackSyncMinutes { get; init; }
}
