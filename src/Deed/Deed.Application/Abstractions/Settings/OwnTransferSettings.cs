namespace Deed.Application.Abstractions.Settings;

public sealed class OwnTransferSettings
{
    public int WindowMinutes { get; init; } = 10;

    public int HoldMinutes { get; init; } = 10;

    public int HistoryWindowMinutes { get; init; } = 15;
}
