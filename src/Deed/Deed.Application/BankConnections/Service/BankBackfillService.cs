using Deed.Application.Abstractions.Services;
using Deed.Application.BankConnections.Responses;
using Deed.Application.BankConnections.Specifications;
using Deed.Application.BankNotifications.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Errors;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using Serilog;

namespace Deed.Application.BankConnections.Service;

internal sealed class BankBackfillService(
    IBankConnectionRepository connectionRepository,
    IBankNotificationRepository notificationRepository,
    IBankConnectionGateway gateway,
    IBankNotificationIngestor ingestor,
    ITokenProtector tokenProtector,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork)
    : IBankBackfillService
{
    private static readonly TimeSpan ChunkWindow = TimeSpan.FromDays(30);
    private static readonly TimeSpan SilenceLimit = TimeSpan.FromDays(1826);
    private const int MaxBackfillFailures = 10;
    private static readonly DateTimeOffset EarliestPossible = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public async Task<BankHistoryImportResponse> ImportHistoryAsync(
        string createdBy,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken cancellationToken)
    {
        var connections = (await connectionRepository
            .GetAllAsync(new ActiveBankConnectionsSpecification(createdBy), cancellationToken)
            .ConfigureAwait(false)).ToList();

        foreach (var connection in connections)
        {
            connection.BackfillFrom = from;
            connection.BackfillCursor = to;
            connection.BackfillStartedAt = to;
            connection.BackfillFailures = 0;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new BankHistoryImportResponse(connections.Count > 0);
    }

    public async Task<bool> HasPendingBackfillAsync(CancellationToken cancellationToken)
        => (await connectionRepository
            .GetAllAsync(new BackfillBankConnectionsSpecification(), cancellationToken)
            .ConfigureAwait(false)).Any();

    public async Task<int> BackfillAsync(CancellationToken cancellationToken)
    {
        var connections = (await connectionRepository
            .GetAllAsync(new BackfillBankConnectionsSpecification(), cancellationToken)
            .ConfigureAwait(false)).ToList();

        var imported = 0;

        foreach (var connection in connections)
        {
            var provider = gateway.ProviderFor(connection);
            var chunks = Math.Max(provider?.MaxChunksPerRun ?? 1, 1);

            for (var chunk = 0; chunk < chunks && connection.BackfillCursor is not null; chunk++)
            {
                var cursorBefore = connection.BackfillCursor;

                try
                {
                    imported += await BackfillConnectionAsync(connection, cancellationToken).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    Log.Error(ex, "Failed to backfill bank history for user {User}", connection.CreatedBy);
                    break;
                }

                if (connection.BackfillCursor is null || connection.BackfillCursor == cursorBefore)
                {
                    break;
                }

                if (provider is not null && provider.ChunkDelay > TimeSpan.Zero && chunk + 1 < chunks)
                {
                    await Task.Delay(provider.ChunkDelay, cancellationToken).ConfigureAwait(false);
                }
            }
        }

        return imported;
    }

    private async Task<int> BackfillConnectionAsync(
        BankConnection connection,
        CancellationToken cancellationToken)
    {
        if (connection.BackfillCursor is not { } cursor || connection.BackfillFrom is not { } floor || cursor <= floor)
        {
            await FinishBackfillAsync(connection, cancellationToken).ConfigureAwait(false);
            return 0;
        }

        var secret = tokenProtector.Unprotect(connection.EncryptedToken);
        var provider = gateway.ProviderFor(connection);

        if (secret is null || provider is null)
        {
            connection.BackfillFrom = null;
            connection.BackfillCursor = null;
            connection.BackfillStartedAt = null;

            if (secret is null)
            {
                await gateway.MarkTokenInvalidAsync(connection, cancellationToken).ConfigureAwait(false);
            }

            return 0;
        }

        if (await gateway.LearnCurrencyAsync(connection, provider, secret, cancellationToken).ConfigureAwait(false))
        {
            return 0;
        }

        var start = cursor - ChunkWindow > floor ? cursor - ChunkWindow : floor;

        var result = await provider
            .GetTransactionsAsync(secret, connection.AccountOf(), start, cursor, cancellationToken)
            .ConfigureAwait(false);

        var state = await connectionRepository.GetBackfillStateAsync(connection.Id, cancellationToken).ConfigureAwait(false);

        if (state is null || state.IsExcluded || state.Cursor != cursor)
        {
            Log.Information("Bank backfill for {User} ({Label}) was changed while it ran, the fetched chunk is dropped", connection.CreatedBy, connection.Label);

            return 0;
        }

        if (!result.IsSuccess)
        {
            if (!result.Errors.Contains(DomainErrors.Bank.RateLimited) && !result.Errors.Contains(DomainErrors.Bank.TokenInvalid))
            {
                connection.BackfillFailures++;

                Log.Warning(
                    "Bank backfill for {User} ({Label}) failed {Count} time(s): {Reason}",
                    connection.CreatedBy,
                    connection.Label,
                    connection.BackfillFailures,
                    result.Errors.FirstOrDefault()?.Code);

                if (connection.BackfillFailures >= MaxBackfillFailures)
                {
                    connection.BackfillFrom = null;
                    connection.BackfillCursor = null;
                    connection.BackfillStartedAt = null;
                    connection.BackfillFailures = 0;
                }
            }

            await gateway.HandleFailureAsync(connection, result.Errors, cancellationToken).ConfigureAwait(false);

            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            return 0;
        }

        var staged = await ingestor.StageHistoryAsync(connection.CreatedBy, connection.Label, connection.Id, connection.Currency, result.Value, cancellationToken).ConfigureAwait(false);

        connection.BackfillFailures = 0;

        var next = start;

        if (provider.MaxItemsPerRequest is { } cap && result.Value.Count >= cap)
        {
            var oldest = result.Value.Min(t => t.OccurredAt);

            if (oldest > start && oldest < cursor)
            {
                next = oldest;
            }
        }

        if (next <= floor || result.Value.Count == 0 && await HasNoOlderHistoryAsync(connection, start, cancellationToken).ConfigureAwait(false))
        {
            Log.Information(
                "Bank backfill for {User} ({Label}) finished at {Start}, requested floor {Floor}",
                connection.CreatedBy,
                connection.Label,
                start,
                floor);

            connection.BackfillFrom = null;
            connection.BackfillCursor = null;
            connection.BackfillStartedAt = null;
        }
        else
        {
            connection.BackfillCursor = next;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (staged > 0)
        {
            await ingestor.AddHistoryToCapitalAsync(connection, start, cancellationToken).ConfigureAwait(false);
        }

        Log.Information(
            "Bank backfill for {User} ({Label}): imported {Imported}, cursor {Cursor}",
            connection.CreatedBy,
            connection.Label,
            staged,
            connection.BackfillCursor);

        return staged;
    }

    private async Task<bool> HasNoOlderHistoryAsync(
        BankConnection connection,
        DateTimeOffset start,
        CancellationToken cancellationToken)
    {
        var now = dateTimeProvider.UtcNow;

        var oldest = await notificationRepository
            .GetOldestAsync(new BankTransactionsSummarySpecification(connection.CreatedBy, connection.Id, EarliestPossible, now), cancellationToken)
            .ConfigureAwait(false);

        return start < (oldest ?? now) - SilenceLimit;
    }

    private async Task FinishBackfillAsync(
        BankConnection connection,
        CancellationToken cancellationToken)
    {
        connection.BackfillFrom = null;
        connection.BackfillCursor = null;
        connection.BackfillStartedAt = null;

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
