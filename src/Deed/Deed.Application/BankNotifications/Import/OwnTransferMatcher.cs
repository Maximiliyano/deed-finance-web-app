using Deed.Application.Abstractions.Settings;
using Deed.Application.BankConnections.Specifications;
using Deed.Application.BankNotifications.Specifications;
using Deed.Application.Capitals.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;
using Microsoft.Extensions.Options;

namespace Deed.Application.BankNotifications.Import;

internal sealed class OwnTransferMatcher(
    ICapitalRepository capitalRepository,
    IBankNotificationRepository notificationRepository,
    IBankConnectionRepository connectionRepository,
    IOptions<OwnTransferSettings> options)
    : IOwnTransferMatcher
{
    public async Task<OwnTransferLookup> FindAsync(Capital capital, BankNotification notification, CancellationToken cancellationToken)
    {
        if (!capital.IsManaged || notification.Direction == BankTransactionDirection.None)
        {
            return OwnTransferLookup.None;
        }

        var others = (await capitalRepository
            .GetAllAsync(new OtherManagedCapitalsSpecification(notification.CreatedBy, capital.Id, tracking: true), cancellationToken)
            .ConfigureAwait(false))
            .Where(c => c.BankConnectionId is not null)
            .GroupBy(c => c.BankConnectionId!.Value)
            .ToDictionary(g => g.Key, g => g.First());

        if (others.Count == 0)
        {
            return OwnTransferLookup.None;
        }

        var window = TimeSpan.FromMinutes(Math.Max(options.Value.WindowMinutes, 0));
        var wanted = notification.Direction == BankTransactionDirection.Outgoing
            ? BankTransactionDirection.Incoming
            : BankTransactionDirection.Outgoing;

        var candidates = await notificationRepository
            .GetAllAsync(
                new OwnTransferCandidatesSpecification(
                    notification.CreatedBy,
                    [.. others.Keys],
                    wanted,
                    notification.OccurredAt - window,
                    notification.OccurredAt + window),
                cancellationToken)
            .ConfigureAwait(false);

        foreach (var candidate in candidates.OrderBy(c => (c.OccurredAt - notification.OccurredAt).Duration()))
        {
            var counterpartCapital = others[candidate.BankConnectionId!.Value];

            if (OwnTransferRule.IsMatch(notification, candidate, window) && InCapitalCurrency(candidate, counterpartCapital))
            {
                return new OwnTransferLookup(new OwnTransferMatch(candidate, counterpartCapital), true);
            }
        }

        var live = await connectionRepository
            .GetAllAsync(new LinkedBankConnectionsSpecification(notification.CreatedBy, [.. others.Keys]), cancellationToken)
            .ConfigureAwait(false);

        return new OwnTransferLookup(null, live.Any());
    }

    private static bool InCapitalCurrency(BankNotification notification, Capital capital)
        => Enum.TryParse<CurrencyType>(notification.Currency, true, out var currency) && currency == capital.Currency;
}
