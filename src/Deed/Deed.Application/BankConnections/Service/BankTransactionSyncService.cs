using Deed.Application.Abstractions.Services;
using Deed.Application.BankConnections.Specifications;
using Deed.Application.BankNotifications.Import;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using Serilog;

namespace Deed.Application.BankConnections.Service;

public sealed class BankTransactionSyncService(
    IBankConnectionRepository connectionRepository,
    IBankConnectionGateway gateway,
    IBankNotificationIngestor ingestor,
    ITokenProtector tokenProtector,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork,
    IManagedCapitalBalanceAligner balanceAligner,
    IMonobankWebhookRegistrar webhookRegistrar)
    : IBankTransactionSyncService
{
    private static readonly TimeSpan Lookback = TimeSpan.FromDays(2);

    public Task<int> SyncAsync(CancellationToken cancellationToken)
        => SyncAsync(new ActiveBankConnectionsSpecification(), force: false, cancellationToken);

    public Task<int> SyncUserAsync(
        string createdBy,
        CancellationToken cancellationToken)
        => SyncAsync(new ActiveBankConnectionsSpecification(createdBy), force: true, cancellationToken);

    public async Task<int> ImportLiveAsync(
        BankConnection connection,
        IReadOnlyCollection<BankTransaction> transactions,
        CancellationToken cancellationToken)
    {
        var ingested = await ingestor.IngestAsync(connection, transactions, false, cancellationToken).ConfigureAwait(false);

        await AlignBalanceAsync(connection, transactions, cancellationToken).ConfigureAwait(false);

        return ingested;
    }

    public Task<int> ImportStatementAsync(
        BankConnection connection,
        IReadOnlyCollection<BankTransaction> transactions,
        CancellationToken cancellationToken)
        => ingestor.IngestStatementAsync(connection, transactions, cancellationToken);

    private async Task<int> SyncAsync(
        ActiveBankConnectionsSpecification specification,
        bool force,
        CancellationToken cancellationToken)
    {
        var connections = (await connectionRepository
            .GetAllAsync(specification, cancellationToken)
            .ConfigureAwait(false)).ToList();

        var created = 0;

        foreach (var connection in connections)
        {
            if (!force && IsFresh(connection))
            {
                continue;
            }

            try
            {
                created += await SyncConnectionAsync(connection, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Log.Error(ex, "Failed to sync bank transactions for user {User}", connection.CreatedBy);
            }
        }

        return created;
    }

    private bool IsFresh(BankConnection connection)
    {
        if (gateway.ProviderFor(connection) is not { } provider)
        {
            return false;
        }

        var interval = provider.MinSyncInterval;

        if (connection.WebhookKey is not null && webhookRegistrar.IsEnabled && webhookRegistrar.FallbackSyncInterval > interval)
        {
            interval = webhookRegistrar.FallbackSyncInterval;
        }

        return interval > TimeSpan.Zero && dateTimeProvider.UtcNow - connection.LastSyncAt < interval;
    }

    private async Task<int> SyncConnectionAsync(
        BankConnection connection,
        CancellationToken cancellationToken)
    {
        var now = dateTimeProvider.UtcNow;
        var secret = tokenProtector.Unprotect(connection.EncryptedToken);

        if (secret is null)
        {
            await gateway.MarkTokenInvalidAsync(connection, cancellationToken).ConfigureAwait(false);
            return 0;
        }

        var provider = gateway.ProviderFor(connection);

        if (provider is null)
        {
            return 0;
        }

        if (await gateway.LearnCurrencyAsync(connection, provider, secret, cancellationToken).ConfigureAwait(false))
        {
            return 0;
        }

        var result = await provider
            .GetTransactionsAsync(secret, connection.AccountOf(), now - Lookback, now, cancellationToken)
            .ConfigureAwait(false);

        if (!result.IsSuccess)
        {
            await gateway.HandleFailureAsync(connection, result.Errors, cancellationToken).ConfigureAwait(false);

            return 0;
        }

        if (connection.Provider == BankProvider.Monobank && connection.WebhookKey is null)
        {
            await webhookRegistrar.RegisterAsync(connection, secret, cancellationToken).ConfigureAwait(false);
        }

        var ingested = await ingestor.IngestAsync(connection, result.Value, true, cancellationToken).ConfigureAwait(false);

        await AlignBalanceAsync(connection, result.Value, cancellationToken).ConfigureAwait(false);

        return ingested;
    }

    private async Task AlignBalanceAsync(
        BankConnection connection,
        IReadOnlyCollection<BankTransaction> transactions,
        CancellationToken cancellationToken)
    {
        if (connection.CapitalId is null)
        {
            return;
        }

        var latest = transactions.Where(t => t.BalanceAfter is not null).MaxBy(t => t.OccurredAt);

        if (latest?.BalanceAfter is not { } balance)
        {
            return;
        }

        if (await balanceAligner.AlignAsync(connection, balance, cancellationToken).ConfigureAwait(false))
        {
            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
