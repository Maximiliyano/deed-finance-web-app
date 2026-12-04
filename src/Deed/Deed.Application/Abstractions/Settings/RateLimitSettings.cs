namespace Deed.Application.Abstractions.Settings;

public sealed class RateLimitSettings
{
    public required int ApiPermitsPerMinute { get; init; }

    public required int BankPermitsPerMinute { get; init; }

    public required int AuthPermitsPerMinute { get; init; }

    public required int SearchPermitsPerMinute { get; init; }

    public required int WebhookPermitsPerMinute { get; init; }
}
