namespace Deed.Application.Abstractions.Settings;

public sealed class AnthropicSettings
{
    public required bool Enabled { get; init; }

    public string? ApiKey { get; init; }

    public required string BaseUrl { get; init; }

    public required string Model { get; init; }

    public required int TimeoutSeconds { get; init; }

    public required int MaxCallsPerRequest { get; init; }
}
