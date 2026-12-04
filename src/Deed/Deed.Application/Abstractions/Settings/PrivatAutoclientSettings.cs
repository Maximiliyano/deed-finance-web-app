namespace Deed.Application.Abstractions.Settings;

public sealed class PrivatAutoclientSettings
{
    public required string BaseUrl { get; init; }

    public required string TransactionsPath { get; init; }

    public required string BalancesPath { get; init; }

    public required int PageLimit { get; init; }

    public required int MaxPages { get; init; }

    public required int PageDelayMs { get; init; }

    public required int ChunksPerRun { get; init; }

    public required int ChunkDelayMs { get; init; }

    public required int SyncIntervalMinutes { get; init; }
}
