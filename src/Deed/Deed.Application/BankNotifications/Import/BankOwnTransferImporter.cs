using Deed.Application.Abstractions.Settings;
using Deed.Application.BankConnections.Specifications;
using Deed.Application.BankNotifications.Specifications;
using Deed.Application.Capitals.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Microsoft.Extensions.Options;
using Serilog;

namespace Deed.Application.BankNotifications.Import;

internal sealed class BankOwnTransferImporter(
    IBankConnectionRepository connectionRepository,
    IBankNotificationRepository notificationRepository,
    ICapitalRepository capitalRepository,
    ITransferRepository transferRepository,
    BankCountedRecordRemover recordRemover,
    IDateTimeProvider dateTimeProvider,
    IOptions<BankPairingSettings> settings)
    : IBankOwnTransferImporter
{
    private readonly Dictionary<string, IReadOnlyList<BankConnection>> _connections = [];

    public async Task<Result?> TryAsync(
        BankConnection connection,
        BankNotification notification,
        BankContactIdentifier? ownIdentifier,
        CancellationToken cancellationToken)
    {
        if (notification.SkipAutomation
            || notification.Kind != BankNotificationKind.Transaction
            || notification.Direction == BankTransactionDirection.None
            || notification.ImportStatus != BankImportStatus.Pending
            || connection.CapitalId is null)
        {
            return null;
        }

        var others = (await ConnectionsAsync(notification.CreatedBy, cancellationToken).ConfigureAwait(false))
            .Where(c => c.Id != connection.Id && c.CapitalId is not null && !c.IsExcluded)
            .ToList();

        if (others.Count == 0)
        {
            return null;
        }

        var looksOwn = ownIdentifier is not null || notification.Type == BankTransactionType.Transfer;
        var window = TimeSpan.FromHours(settings.Value.PairWindowHours);
        var incoming = notification.Direction == BankTransactionDirection.Incoming;

        var found = (await notificationRepository
            .GetAllAsync(
                new BankPairCandidatesSpecification(
                    notification.CreatedBy,
                    [.. others.Select(c => c.Id)],
                    incoming ? BankTransactionDirection.Outgoing : BankTransactionDirection.Incoming,
                    notification.Amount,
                    notification.Currency,
                    notification.OccurredAt - window,
                    notification.OccurredAt + window),
                cancellationToken)
            .ConfigureAwait(false))
            .Where(c => looksOwn || c.Type == BankTransactionType.Transfer)
            .ToList();

        var candidates = new List<(BankNotification Notification, BankConnection Connection)>();

        foreach (var candidate in found)
        {
            var candidateConnection = others.First(c => c.Id == candidate.BankConnectionId);

            if (candidate.ImportStatus == BankImportStatus.Imported
                && !await recordRemover
                    .CanRemoveAsync(candidate, candidateConnection.CapitalId!.Value, candidate.Direction == BankTransactionDirection.Incoming, cancellationToken)
                    .ConfigureAwait(false))
            {
                continue;
            }

            candidates.Add((candidate, candidateConnection));
        }

        if (candidates.Count == 0)
        {
            return Hold(notification, incoming && looksOwn);
        }

        if (candidates.Count > 1 || await HasCompetitorAsync(connection, notification, candidates[0].Notification, window, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure(DomainErrors.Bank.PairAmbiguous);
        }

        return await PairAsync(connection, notification, candidates[0].Notification, candidates[0].Connection, cancellationToken).ConfigureAwait(false);
    }

    public async Task<bool> PairKnownAsync(
        BankConnection connection,
        BankNotification notification,
        BankConnection otherConnection,
        BankNotification other,
        CancellationToken cancellationToken)
        => await PairAsync(connection, notification, other, otherConnection, cancellationToken).ConfigureAwait(false) is { IsSuccess: true };

    private Result? Hold(
        BankNotification notification,
        bool holdable)
    {
        if (!holdable)
        {
            return null;
        }

        var now = dateTimeProvider.UtcNow;

        notification.HeldUntil ??= now.AddHours(settings.Value.HoldHours);

        return notification.HeldUntil > now ? Result.Failure(DomainErrors.Bank.WaitingForPair) : null;
    }

    private async Task<bool> HasCompetitorAsync(
        BankConnection connection,
        BankNotification notification,
        BankNotification candidate,
        TimeSpan window,
        CancellationToken cancellationToken)
    {
        var mirror = await notificationRepository
            .GetAllAsync(
                new BankPairCandidatesSpecification(
                    notification.CreatedBy,
                    [connection.Id],
                    notification.Direction,
                    notification.Amount,
                    notification.Currency,
                    candidate.OccurredAt - window,
                    candidate.OccurredAt + window),
                cancellationToken)
            .ConfigureAwait(false);

        return mirror.Any(n => n.Id != notification.Id);
    }

    private async Task<Result?> PairAsync(
        BankConnection connection,
        BankNotification notification,
        BankNotification candidate,
        BankConnection candidateConnection,
        CancellationToken cancellationToken)
    {
        var outgoing = notification.Direction == BankTransactionDirection.Outgoing;
        var sourceNotification = outgoing ? notification : candidate;
        var destinationNotification = outgoing ? candidate : notification;
        var sourceConnection = outgoing ? connection : candidateConnection;
        var destinationConnection = outgoing ? candidateConnection : connection;

        var source = await LoadCapitalAsync(sourceConnection.CapitalId!.Value, notification.CreatedBy, cancellationToken).ConfigureAwait(false);
        var destination = await LoadCapitalAsync(destinationConnection.CapitalId!.Value, notification.CreatedBy, cancellationToken).ConfigureAwait(false);

        if (source is null
            || destination is null
            || source.Id == destination.Id
            || source.OnlyForSavings
            || !Enum.TryParse<CurrencyType>(notification.Currency, true, out var currency)
            || source.Currency != currency
            || destination.Currency != currency)
        {
            return null;
        }

        if (sourceNotification.ImportStatus == BankImportStatus.Imported
            && !await recordRemover.RemoveAsync(sourceNotification, source, false, cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        if (destinationNotification.ImportStatus == BankImportStatus.Imported
            && !await recordRemover.RemoveAsync(destinationNotification, destination, true, cancellationToken).ConfigureAwait(false))
        {
            return null;
        }

        source.Balance -= notification.Amount;
        destination.Balance += notification.Amount;

        transferRepository.Create(new Transfer
        {
            Amount = notification.Amount,
            DestinationAmount = notification.Amount,
            SourceCapitalId = source.Id,
            DestinationCapitalId = destination.Id,
            BankExternalId = sourceNotification.ExternalId,
            PairedExternalId = destinationNotification.ExternalId,
            CreatedBy = notification.CreatedBy
        });

        foreach (var side in new[] { notification, candidate })
        {
            side.ImportStatus = BankImportStatus.Imported;
            side.HeldUntil = null;
        }

        Log.Information(
            "Bank transactions {First} and {Second} of {User} recorded as one transfer between own accounts",
            sourceNotification.ExternalId,
            destinationNotification.ExternalId,
            notification.CreatedBy);

        return Result.Success();
    }

    private async Task<Capital?> LoadCapitalAsync(
        int id,
        string createdBy,
        CancellationToken cancellationToken)
        => await capitalRepository
            .GetAsync(new CapitalByIdSpecification(id, createdBy, tracking: true), cancellationToken)
            .ConfigureAwait(false);

    private async Task<IReadOnlyList<BankConnection>> ConnectionsAsync(
        string createdBy,
        CancellationToken cancellationToken)
    {
        if (!_connections.TryGetValue(createdBy, out var connections))
        {
            connections = [.. await connectionRepository
                .GetAllAsync(new BankConnectionByUserSpecification(createdBy), cancellationToken)
                .ConfigureAwait(false)];

            _connections[createdBy] = connections;
        }

        return connections;
    }
}
