namespace Deed.Application.Abstractions.Settings;

public sealed class BankPairingSettings
{
    public required int HoldHours { get; init; }

    public required int PairWindowHours { get; init; }

    public required int RepaymentMaxDays { get; init; }
}
