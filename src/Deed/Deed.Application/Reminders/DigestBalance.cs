
namespace Deed.Application.Reminders;

internal sealed record DigestBalance(
    decimal Total,
    IReadOnlyList<DigestCapital> Capitals);
