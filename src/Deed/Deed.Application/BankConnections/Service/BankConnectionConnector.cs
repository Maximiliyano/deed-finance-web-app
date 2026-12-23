using Deed.Application.Abstractions.Services;
using Deed.Application.Auth;
using Deed.Application.BankConnections.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.BankConnections.Service;

internal sealed class BankConnectionConnector(
    IUser user,
    IBankConnectionRepository repository,
    ITokenProtector tokenProtector,
    IDateTimeProvider dateTimeProvider,
    IUnitOfWork unitOfWork,
    IBankNotificationIngestor ingestor,
    IBankConnectionCapitalGenerator capitalGenerator,
    IBankBackfillTrigger backfillTrigger,
    IMonobankWebhookRegistrar webhookRegistrar)
    : IBankConnectionConnector
{
    internal const int FullHistoryDays = 3650;
    internal const int RecentHistoryDays = 30;

    public async Task<Result> ConnectAsync(
        BankConnectionDraft draft,
        CancellationToken cancellationToken)
    {
        var now = dateTimeProvider.UtcNow;

        var existing = await repository
            .GetAsync(new BankConnectionByAccountSpecification(user.Id, draft.Provider, draft.Iban, tracking: true), cancellationToken)
            .ConfigureAwait(false);

        var encrypted = tokenProtector.Protect(draft.Token);
        var label = BankConnectionExtensions.NormalizeLabel(draft.Label) ?? existing?.Label ?? draft.DefaultLabel;
        var currency = string.IsNullOrWhiteSpace(draft.Currency) ? null : draft.Currency.Trim().ToUpperInvariant();

        BankConnection connection;

        if (existing is null)
        {
            connection = new BankConnection
            {
                Provider = draft.Provider,
                EncryptedToken = encrypted,
                AccountIban = draft.Iban,
                ProviderAccountId = draft.ProviderAccountId,
                Label = label,
                Currency = currency,
                Status = BankConnectionStatus.Active,
                LastSyncAt = now
            };

            repository.Create(connection);
        }
        else
        {
            connection = existing;
            existing.EncryptedToken = encrypted;
            existing.ProviderAccountId = draft.ProviderAccountId ?? existing.ProviderAccountId;
            existing.Label = label;
            existing.Currency = currency ?? existing.Currency;
            existing.Status = BankConnectionStatus.Active;
            existing.LastSyncAt = now;
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (draft.Provider == BankProvider.Monobank)
        {
            await webhookRegistrar.RegisterAsync(connection, draft.Token, cancellationToken).ConfigureAwait(false);
        }

        var imported = await ingestor
            .StageHistoryAsync(user.Id, label, connection.Id, connection.Currency, draft.History, cancellationToken)
            .ConfigureAwait(false);

        if (connection.BackfillCursor is null)
        {
            connection.BackfillStartedAt = draft.HistoryStart;
        }

        connection.BackfillFrom ??= now.AddDays(-FullHistoryDays);
        connection.BackfillCursor ??= draft.HistoryStart;

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var completed = await CompleteAsync(connection, draft.GenerateCapital, draft.Balance, cancellationToken).ConfigureAwait(false);

        Log.Information("Bank connection ({Provider}) saved for {User}, imported {Imported} historical transactions", draft.Provider, user.Id, imported);

        return completed;
    }

    public async Task<Result> CompleteAsync(
        BankConnection connection,
        bool generateCapital,
        decimal? balance,
        CancellationToken cancellationToken)
    {
        if (generateCapital)
        {
            var generated = await capitalGenerator.GenerateAsync(connection, balance, cancellationToken).ConfigureAwait(false);

            if (!generated.IsSuccess && !generated.Errors.Contains(DomainErrors.Bank.CapitalAlreadyGenerated))
            {
                return Result.Failure(generated.Errors);
            }
        }

        await backfillTrigger.TriggerAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}
