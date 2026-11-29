using Deed.Domain.Entities;

namespace Deed.Application.BankNotifications.Import;

public interface IOwnTransferMatcher
{
    Task<OwnTransferLookup> FindAsync(Capital capital, BankNotification notification, CancellationToken cancellationToken);
}

public sealed record OwnTransferMatch(BankNotification Counterpart, Capital CounterpartCapital);

public sealed record OwnTransferLookup(OwnTransferMatch? Match, bool CounterpartMayArrive)
{
    public static OwnTransferLookup None { get; } = new(null, false);
}
