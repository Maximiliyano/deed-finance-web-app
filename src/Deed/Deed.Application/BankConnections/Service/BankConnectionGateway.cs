using Deed.Application.Abstractions.Services;
using Deed.Application.BankNotifications.Import;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.BankConnections.Service;

internal sealed class BankConnectionGateway(
    IEnumerable<IBankStatementProvider> providers,
    IBankNotificationRepository notificationRepository,
    IBankNotificationPublisher publisher,
    IBankCategorySuggester suggester,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider)
    : IBankConnectionGateway
{
    public IBankStatementProvider? ProviderFor(BankConnection connection)
        => providers.FirstOrDefault(p => p.Provider == connection.Provider);

    public async Task<bool> LearnCurrencyAsync(
        BankConnection connection,
        IBankStatementProvider provider,
        string secret,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(connection.Currency) || provider is not IMonobankService monobank || connection.ProviderAccountId is null)
        {
            return false;
        }

        var accounts = await monobank.GetAccountsAsync(secret, cancellationToken).ConfigureAwait(false);

        if (!accounts.IsSuccess)
        {
            return true;
        }

        var account = accounts.Value.FirstOrDefault(a => a.Id == connection.ProviderAccountId);

        if (account is null || string.IsNullOrWhiteSpace(account.Currency))
        {
            return true;
        }

        connection.Currency = account.Currency;

        await notificationRepository.SetCurrencyAsync(connection.CreatedBy, connection.Id, account.Currency, cancellationToken).ConfigureAwait(false);
        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Information("Bank account currency learned for {User} ({Label}): {Currency}", connection.CreatedBy, connection.Label, account.Currency);

        return true;
    }

    public async Task MarkTokenInvalidAsync(
        BankConnection connection,
        CancellationToken cancellationToken)
    {
        connection.Status = BankConnectionStatus.TokenInvalid;
        connection.BackfillFrom = null;
        connection.BackfillCursor = null;
        connection.BackfillStartedAt = null;

        var issue = new BankNotification
        {
            Kind = BankNotificationKind.ConnectionIssue,
            Direction = BankTransactionDirection.None,
            Type = BankTransactionType.None,
            AccountLabel = BankStrings.Truncate(connection.Label, 64),
            ExternalId = $"token-invalid:{Guid.NewGuid():N}",
            OccurredAt = dateTimeProvider.UtcNow,
            CreatedBy = connection.CreatedBy
        };

        notificationRepository.CreateRange([issue]);

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Warning("Bank token is invalid for user {User}", connection.CreatedBy);

        await BankNotificationPublishing.PublishSafelyAsync(publisher, suggester, connection.CreatedBy, [issue], cancellationToken).ConfigureAwait(false);
    }

    public async Task HandleFailureAsync(
        BankConnection connection,
        IList<Error> errors,
        CancellationToken cancellationToken)
    {
        if (errors.Contains(DomainErrors.Bank.TokenInvalid))
        {
            await MarkTokenInvalidAsync(connection, cancellationToken).ConfigureAwait(false);
        }
        else if (errors.Contains(DomainErrors.Bank.RateLimited))
        {
            Log.Information("Bank rate limit reached for {User} ({Label}), will retry on the next run", connection.CreatedBy, connection.Label);
        }
    }
}
