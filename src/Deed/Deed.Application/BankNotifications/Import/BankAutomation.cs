using Deed.Application.BankConnections.Specifications;
using Deed.Application.BankContacts;
using Deed.Domain.Entities;
using Deed.Domain.Repositories;

namespace Deed.Application.BankNotifications.Import;

internal sealed class BankAutomation(
    IBankContactRepository contactRepository,
    IBankConnectionRepository connectionRepository,
    IBankOwnTransferImporter ownTransferImporter,
    IBankPersonImporter personImporter)
    : IBankAutomation
{
    private readonly Dictionary<string, IReadOnlyList<BankContact>> _contacts = [];
    private readonly Dictionary<string, IReadOnlyList<BankConnection>> _connections = [];

    public async Task<BankAutomationDecision> DecideAsync(
        BankConnection connection,
        BankNotification notification,
        CancellationToken cancellationToken)
    {
        if (!_contacts.TryGetValue(notification.CreatedBy, out var contacts))
        {
            contacts = await contactRepository.GetByUserAsync(notification.CreatedBy, cancellationToken).ConfigureAwait(false);
            _contacts[notification.CreatedBy] = contacts;
        }

        var match = BankCounterpartyMatcher.Match(notification, contacts);

        if (match is { Contact.IsOwn: false })
        {
            return await personImporter.TryAsync(connection, notification, match, cancellationToken).ConfigureAwait(false);
        }

        var mentionsOwnAccount = await MentionsOwnAccountAsync(connection, notification, cancellationToken).ConfigureAwait(false);

        var result = await ownTransferImporter
            .TryAsync(connection, notification, match is { Contact.IsOwn: true } || mentionsOwnAccount, cancellationToken)
            .ConfigureAwait(false);

        return result switch
        {
            null => BankAutomationDecision.Continue,
            { IsSuccess: true } => BankAutomationDecision.Done,
            _ => BankAutomationDecision.Stop(result)
        };
    }

    private async Task<bool> MentionsOwnAccountAsync(
        BankConnection connection,
        BankNotification notification,
        CancellationToken cancellationToken)
    {
        if (!_connections.TryGetValue(notification.CreatedBy, out var connections))
        {
            connections = [.. await connectionRepository
                .GetAllAsync(new BankConnectionByUserSpecification(notification.CreatedBy), cancellationToken)
                .ConfigureAwait(false)];

            _connections[notification.CreatedBy] = connections;
        }

        var own = BankOwnIdentifiersBuilder.Build(connections.Where(c => c.Id != connection.Id));

        return BankCounterpartyMatcher.MentionsOwnAccount(notification, own);
    }
}
