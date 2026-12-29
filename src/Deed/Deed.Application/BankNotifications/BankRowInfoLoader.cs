using Deed.Application.Auth;
using Deed.Application.BankNotifications.Responses;
using Deed.Application.BankNotifications.Specifications;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;

namespace Deed.Application.BankNotifications;

internal sealed class BankRowInfoLoader(
    IUser user,
    IBankNotificationRepository repository)
{
    private static readonly IReadOnlyDictionary<string, BankRowInfo> None = new Dictionary<string, BankRowInfo>();

    internal async Task<IReadOnlyDictionary<string, BankRowInfo>> LoadAsync(
        IEnumerable<string?> externalIds,
        CancellationToken cancellationToken)
    {
        var ids = externalIds.OfType<string>().Distinct(StringComparer.Ordinal).ToList();

        if (ids.Count == 0)
        {
            return None;
        }

        var found = await repository
            .GetAllAsync(new BankNotificationsByExternalIdsSpecification(user.Id, ids), cancellationToken)
            .ConfigureAwait(false);

        return found.ToDictionary(
            n => n.ExternalId,
            n => new BankRowInfo(
                n.Id,
                n.Type.ToString(),
                n.Counterparty,
                n.CounterpartyAccount,
                n.AccountLabel,
                n.BalanceAfter,
                n.OccurredAt,
                n.ImportStatus.ToString(),
                n.ImportStatus == BankImportStatus.Pending ? n.ReviewReason : null),
            StringComparer.Ordinal);
    }
}
