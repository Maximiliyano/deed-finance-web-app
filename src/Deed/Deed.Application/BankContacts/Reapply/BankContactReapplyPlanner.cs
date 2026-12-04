using Deed.Application.BankContacts.Responses;
using Deed.Application.BankNotifications.Import;
using Deed.Domain.Entities;
using Deed.Domain.Enums;

namespace Deed.Application.BankContacts.Reapply;

internal static class BankContactReapplyPlanner
{
    internal const string AmbiguousPair = "Several transactions could be the other side of this transfer.";
    internal const string RepaymentUnclear = "An open debt with this person exists but the payment does not match it exactly.";

    internal static IReadOnlyList<BankReapplyAction> Plan(BankReapplyInput input)
    {
        var matches = new Dictionary<int, BankCounterpartyMatch?>();

        BankCounterpartyMatch? MatchOf(BankNotification notification)
        {
            if (!matches.TryGetValue(notification.Id, out var match))
            {
                match = BankCounterpartyMatcher.Match(notification, input.Contacts);
                matches[notification.Id] = match;
            }

            return match;
        }

        var eligible = input.Notifications
            .Where(n => IsEligible(n, input))
            .OrderBy(n => n.OccurredAt)
            .ThenBy(n => n.Id)
            .ToList();

        var actions = new List<BankReapplyAction>();
        var debtContacts = LinkDebts(input, MatchOf, actions);
        var used = PairOwnTransfers(input, eligible, MatchOf, actions);

        PlanPeople(input, eligible, used, debtContacts, MatchOf, actions);

        return actions;
    }

    internal static BankContactReapplySkippedResponse Summarize(
        BankReapplyInput input,
        IReadOnlyList<BankReapplyAction> plan)
    {
        var touched = new HashSet<int>();

        foreach (var action in plan)
        {
            touched.Add(action.Notification.Id);

            if (action.Other is not null)
            {
                touched.Add(action.Other.Id);
            }
        }

        var candidates = input.Notifications
            .Where(n => n.Kind == BankNotificationKind.Transaction
                && n.Direction != BankTransactionDirection.None
                && n.ImportStatus is BankImportStatus.Pending or BankImportStatus.Imported)
            .ToList();

        var yourChoice = candidates.Count(n => n.SkipAutomation);
        var excluded = candidates.Count(n => !n.SkipAutomation && !HasLiveConnection(n, input));
        var converted = candidates.Count(n => !n.SkipAutomation
            && HasLiveConnection(n, input)
            && n.ImportStatus == BankImportStatus.Imported
            && !input.RecordCategories.ContainsKey(n.ExternalId));
        var noMatch = candidates.Count(n => IsEligible(n, input) && !touched.Contains(n.Id));

        return new BankContactReapplySkippedResponse(yourChoice, excluded, converted, noMatch);
    }

    private static bool HasLiveConnection(
        BankNotification notification,
        BankReapplyInput input)
        => notification.BankConnectionId is { } connectionId
            && input.Connections.TryGetValue(connectionId, out var connection)
            && !connection.IsExcluded
            && connection.CapitalId is not null;

    private static bool IsEligible(
        BankNotification notification,
        BankReapplyInput input)
        => notification.Kind == BankNotificationKind.Transaction
            && notification.Direction != BankTransactionDirection.None
            && !notification.SkipAutomation
            && notification.BankConnectionId is { } connectionId
            && input.Connections.TryGetValue(connectionId, out var connection)
            && !connection.IsExcluded
            && connection.CapitalId is not null
            && (notification.ImportStatus == BankImportStatus.Pending
                || notification.ImportStatus == BankImportStatus.Imported && input.RecordCategories.ContainsKey(notification.ExternalId));

    private static Dictionary<int, int> LinkDebts(
        BankReapplyInput input,
        Func<BankNotification, BankCounterpartyMatch?> matchOf,
        List<BankReapplyAction> actions)
    {
        var origins = new Dictionary<string, BankNotification>(StringComparer.Ordinal);

        foreach (var notification in input.Notifications)
        {
            origins.TryAdd(notification.ExternalId, notification);
        }

        var contactOfDebt = new Dictionary<int, int>();

        foreach (var debt in input.OpenDebts)
        {
            if (debt.ContactId is { } contactId)
            {
                contactOfDebt[debt.Id] = contactId;

                continue;
            }

            if (debt.BankExternalId is { } externalId
                && origins.TryGetValue(externalId, out var origin)
                && matchOf(origin) is { Contact.IsOwn: false } match)
            {
                contactOfDebt[debt.Id] = match.Contact.Id;
                actions.Add(new BankReapplyAction(BankReapplyKind.LinkDebt, origin, Match: match, Debt: debt));
            }
        }

        return contactOfDebt;
    }

    private static HashSet<int> PairOwnTransfers(
        BankReapplyInput input,
        List<BankNotification> eligible,
        Func<BankNotification, BankCounterpartyMatch?> matchOf,
        List<BankReapplyAction> actions)
    {
        var used = new HashSet<int>();
        var window = TimeSpan.FromHours(input.Settings.PairWindowHours);

        bool IsOwn(BankNotification n) => matchOf(n) is { Contact.IsOwn: true };

        var pool = eligible.Where(n => matchOf(n) is not { Contact.IsOwn: false }).ToList();
        var outgoing = pool.Where(n => n.Direction == BankTransactionDirection.Outgoing).ToList();
        var incomingByAmount = pool.Where(n => n.Direction == BankTransactionDirection.Incoming).ToLookup(n => n.Amount);

        var partners = new Dictionary<int, List<BankNotification>>();

        foreach (var source in outgoing)
        {
            foreach (var destination in incomingByAmount[source.Amount])
            {
                if (source.BankConnectionId == destination.BankConnectionId
                    || !string.Equals(source.Currency, destination.Currency, StringComparison.OrdinalIgnoreCase)
                    || (source.OccurredAt - destination.OccurredAt).Duration() > window
                    || !(IsOwn(source) || IsOwn(destination) || source.Type == BankTransactionType.Transfer && destination.Type == BankTransactionType.Transfer))
                {
                    continue;
                }

                AddPartner(partners, source, destination);
                AddPartner(partners, destination, source);
            }
        }

        foreach (var source in outgoing)
        {
            if (partners.TryGetValue(source.Id, out var options)
                && options.Count == 1
                && partners[options[0].Id].Count == 1)
            {
                used.Add(source.Id);
                used.Add(options[0].Id);
                actions.Add(new BankReapplyAction(BankReapplyKind.OwnTransfer, source, Other: options[0]));
            }
        }

        foreach (var row in pool.Where(n => !used.Contains(n.Id) && partners.ContainsKey(n.Id)))
        {
            if (IsOwn(row) || partners[row.Id].Any(IsOwn))
            {
                actions.Add(new BankReapplyAction(BankReapplyKind.NeedsYou, row, Reason: AmbiguousPair));
            }
        }

        return used;
    }

    private static void AddPartner(
        Dictionary<int, List<BankNotification>> partners,
        BankNotification row,
        BankNotification partner)
    {
        if (!partners.TryGetValue(row.Id, out var list))
        {
            list = [];
            partners[row.Id] = list;
        }

        list.Add(partner);
    }

    private static void PlanPeople(
        BankReapplyInput input,
        List<BankNotification> eligible,
        HashSet<int> used,
        Dictionary<int, int> debtContacts,
        Func<BankNotification, BankCounterpartyMatch?> matchOf,
        List<BankReapplyAction> actions)
    {
        var open = new Dictionary<int, List<Debt>>();

        foreach (var debt in input.OpenDebts.Where(d => debtContacts.ContainsKey(d.Id)))
        {
            if (!open.TryGetValue(debtContacts[debt.Id], out var list))
            {
                list = [];
                open[debtContacts[debt.Id]] = list;
            }

            list.Add(debt);
        }

        foreach (var notification in eligible.Where(n => !used.Contains(n.Id)))
        {
            if (matchOf(notification) is not { Contact.IsOwn: false } match
                || !Enum.TryParse<CurrencyType>(notification.Currency, true, out var currency))
            {
                continue;
            }

            var contact = match.Contact;
            var connection = input.Connections[notification.BankConnectionId!.Value];

            if (!open.TryGetValue(contact.Id, out var debts))
            {
                debts = [];
                open[contact.Id] = debts;
            }

            var repayment = BankDebtRepaymentMatcher.Match(notification, match.ByIdentifier, debts, connection.CapitalId, input.Settings.RepaymentMaxDays);

            if (repayment.Debt is { } closed)
            {
                debts.Remove(closed);
                actions.Add(new BankReapplyAction(BankReapplyKind.Repayment, notification, Match: match, Debt: closed));

                continue;
            }

            if (repayment.Unclear)
            {
                actions.Add(new BankReapplyAction(BankReapplyKind.NeedsYou, notification, Match: match, Reason: RepaymentUnclear));

                continue;
            }

            switch (contact.Kind)
            {
                case BankContactKind.Debt:
                    debts.Add(NewDebt(notification, contact, currency, connection));
                    actions.Add(new BankReapplyAction(BankReapplyKind.Debt, notification, Match: match));
                    break;
                case BankContactKind.Gift:
                    PlanGift(input, notification, match, actions);
                    break;
            }
        }
    }

    private static void PlanGift(
        BankReapplyInput input,
        BankNotification notification,
        BankCounterpartyMatch match,
        List<BankReapplyAction> actions)
    {
        var giftCategoryId = notification.Direction == BankTransactionDirection.Outgoing
            ? input.GiftExpenseCategoryId
            : input.GiftIncomeCategoryId;

        if (giftCategoryId is not { } categoryId
            || input.RecordCategories.TryGetValue(notification.ExternalId, out var current) && current == categoryId)
        {
            return;
        }

        actions.Add(new BankReapplyAction(BankReapplyKind.Gift, notification, Match: match, CategoryId: categoryId));
    }

    private static Debt NewDebt(
        BankNotification notification,
        BankContact contact,
        CurrencyType currency,
        BankConnection connection)
    {
        var incoming = notification.Direction == BankTransactionDirection.Incoming;

        return new Debt
        {
            Item = contact.Name,
            Amount = notification.Amount,
            Currency = currency,
            Source = incoming ? contact.Name : "Me",
            Recipient = incoming ? "Me" : contact.Name,
            BorrowedAt = notification.OccurredAt,
            Direction = incoming ? DebtDirection.Borrowed : DebtDirection.Lent,
            CapitalId = connection.CapitalId,
            BankExternalId = notification.ExternalId,
            ContactId = contact.Id
        };
    }
}
