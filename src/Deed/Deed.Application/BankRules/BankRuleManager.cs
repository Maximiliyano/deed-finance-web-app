using Deed.Application.Auth;
using Deed.Application.BankConnections.Specifications;
using Deed.Application.BankNotifications.Import;
using Deed.Application.BankNotifications.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;

namespace Deed.Application.BankRules;

internal sealed class BankRuleManager(
    IUser user,
    IBankRuleRepository rules,
    IBankNotificationRepository notifications,
    IBankConnectionRepository connections)
{
    private const int MinTextLength = 3;
    private const int MaxCounterpartyLength = 128;
    private const int MaxConvertedRows = 2000;

    internal static bool IsUsableText(
        BankNotification notification,
        string text)
        => text.Length is >= MinTextLength and <= MaxCounterpartyLength
            && text.Any(char.IsLetter)
            && BankTransactionImporter.Mentions(notification, text);

    internal static string? NameOf(BankNotification notification)
    {
        var name = notification.Counterparty?.Trim();

        if (string.IsNullOrEmpty(name))
        {
            return null;
        }

        return name.Length <= MaxCounterpartyLength ? name : name[..MaxCounterpartyLength];
    }

    internal async Task SaveAsync(
        string counterparty,
        BankTransactionDirection direction,
        BankRuleAction action,
        int? capitalId,
        int? categoryId,
        CancellationToken cancellationToken)
    {
        var existing = (await rules.GetByUserAsync(user.Id, cancellationToken).ConfigureAwait(false))
            .FirstOrDefault(r => r.Direction == direction && string.Equals(r.Counterparty, counterparty, StringComparison.OrdinalIgnoreCase));

        if (existing is not null)
        {
            existing.Action = action;
            existing.CapitalId = capitalId;
            existing.CategoryId = categoryId;

            return;
        }

        rules.Create(new BankRule
        {
            Counterparty = counterparty,
            Direction = direction,
            Action = action,
            CapitalId = capitalId,
            CategoryId = categoryId
        });
    }

    internal async Task<int> ConvertPastAsync(
        BankNotification current,
        string counterparty,
        Func<BankConnection, BankNotification, Task<bool>> apply,
        CancellationToken cancellationToken)
    {
        var byId = (await connections
            .GetAllAsync(new BankConnectionByUserSpecification(user.Id), cancellationToken)
            .ConfigureAwait(false))
            .ToDictionary(c => c.Id);

        var candidates = (await notifications
            .GetAllAsync(new BankNotificationsByUserSpecification(user.Id, take: MaxConvertedRows, kind: BankNotificationKind.Transaction, tracking: true), cancellationToken)
            .ConfigureAwait(false))
            .Where(n => n.Id != current.Id
                && n.Direction == current.Direction
                && n.ImportStatus is BankImportStatus.Pending or BankImportStatus.Imported
                && BankTransactionImporter.Mentions(n, counterparty));

        var converted = 0;

        foreach (var candidate in candidates)
        {
            if (candidate.BankConnectionId is not { } id || !byId.TryGetValue(id, out var connection) || connection.IsExcluded)
            {
                continue;
            }

            if (await apply(connection, candidate).ConfigureAwait(false))
            {
                converted++;
            }
        }

        return converted;
    }
}
