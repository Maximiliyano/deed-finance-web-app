namespace Deed.Application.BankContacts;

internal sealed record BankOwnIdentifiers(
    IReadOnlySet<string> CardTails,
    IReadOnlySet<string> Ibans)
{
    internal static BankOwnIdentifiers Empty { get; } = new(new HashSet<string>(), new HashSet<string>());

    internal bool IsEmpty => CardTails.Count == 0 && Ibans.Count == 0;
}
