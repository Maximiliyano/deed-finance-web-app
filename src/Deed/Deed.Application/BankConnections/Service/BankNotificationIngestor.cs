using System.Globalization;
using System.Net;
using Deed.Application.Abstractions.Services;
using Deed.Application.Abstractions.Settings;
using Deed.Application.BankNotifications;
using Deed.Application.BankNotifications.Import;
using Deed.Application.BankNotifications.Responses;
using Deed.Application.UserSettings;
using Deed.Application.BankNotifications.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using Microsoft.Extensions.Options;
using Serilog;

namespace Deed.Application.BankConnections.Service;

internal sealed class BankNotificationIngestor(
    IBankNotificationRepository notificationRepository,
    IUserSettingsRepository userSettingsRepository,
    IBankTransactionImporter importer,
    IEmailService emailService,
    IBankNotificationPublisher publisher,
    IBankCategorySuggester suggester,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    IBankHistoryCapitalImporter historyImporter,
    IOptions<WebUrlSettings> webUrl)
    : IBankNotificationIngestor
{
    private static readonly TimeSpan HeldLookback = TimeSpan.FromDays(30);
    private static readonly TimeSpan BaselineTolerance = TimeSpan.FromMinutes(10);
    private const int MaxExternalIdLength = 128;

    public async Task<int> IngestAsync(
        BankConnection connection,
        IReadOnlyCollection<BankTransaction> transactions,
        bool markSynced,
        CancellationToken cancellationToken)
    {
        var baseline = BaselineOf(connection);

        return await IngestCurrentAsync(
            connection,
            transactions.Where(t => t.OccurredAt >= baseline).ToList(),
            transactions.Count,
            markSynced,
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<int> IngestStatementAsync(
        BankConnection connection,
        IReadOnlyCollection<BankTransaction> transactions,
        CancellationToken cancellationToken)
    {
        var baseline = BaselineOf(connection);

        var history = transactions.Where(t => t.OccurredAt < baseline).ToList();

        if (history.Count > 0)
        {
            await StageHistoryAsync(connection.CreatedBy, connection.Label, connection.Id, connection.Currency, history, cancellationToken).ConfigureAwait(false);
        }

        var created = await IngestCurrentAsync(
            connection,
            transactions.Where(t => t.OccurredAt >= baseline).ToList(),
            transactions.Count,
            true,
            cancellationToken).ConfigureAwait(false);

        if (history.Count > 0)
        {
            await AddHistoryToCapitalAsync(connection, history.Min(t => t.OccurredAt), cancellationToken).ConfigureAwait(false);
        }

        return created;
    }

    public async Task<int> StageHistoryAsync(
        string createdBy,
        string label,
        int? connectionId,
        string? currency,
        IReadOnlyCollection<BankTransaction> transactions,
        CancellationToken cancellationToken)
    {
        var candidates = InAccountCurrency(transactions, currency)
            .GroupBy(t => t.ExternalId, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();

        if (connectionId is { } id)
        {
            await RepairAttributionAsync(createdBy, label, id, candidates, cancellationToken).ConfigureAwait(false);
        }

        var fresh = await FilterNewAsync(createdBy, candidates, cancellationToken).ConfigureAwait(false);

        if (fresh.Count > 0)
        {
            notificationRepository.CreateRange(fresh.Select(t => ToNotification(createdBy, label, connectionId, t, isRead: true, BankImportStatus.None)));
        }

        return fresh.Count;
    }

    public async Task AddHistoryToCapitalAsync(
        BankConnection connection,
        DateTimeOffset from,
        CancellationToken cancellationToken)
    {
        if (connection.CapitalId is null)
        {
            return;
        }

        try
        {
            await historyImporter.ImportAsync(connection, from, false, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.Warning(ex, "Could not add imported bank history of {User} ({Label}) to its capital", connection.CreatedBy, connection.Label);
        }
    }

    private static DateTimeOffset BaselineOf(BankConnection connection)
        => connection.CreatedAt - BaselineTolerance;

    private async Task<int> IngestCurrentAsync(
        BankConnection connection,
        IReadOnlyCollection<BankTransaction> current,
        int fetched,
        bool markSynced,
        CancellationToken cancellationToken)
    {
        var now = dateTimeProvider.UtcNow;

        var candidates = InAccountCurrency(current, connection.Currency)
            .GroupBy(t => t.ExternalId, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();

        await RepairAttributionAsync(connection.CreatedBy, connection.Label, connection.Id, candidates, cancellationToken).ConfigureAwait(false);

        var fresh = await FilterNewAsync(connection.CreatedBy, candidates, cancellationToken).ConfigureAwait(false);

        if (markSynced)
        {
            connection.LastSyncAt = now;
        }

        var status = connection.CapitalId is null ? BankImportStatus.None : BankImportStatus.Pending;

        var notifications = fresh
            .Select(t => ToNotification(connection.CreatedBy, connection.Label, connection.Id, t, isRead: false, status))
            .ToList();

        if (connection.AutoImport)
        {
            await RetryHeldAsync(connection, now, cancellationToken).ConfigureAwait(false);
        }

        if (notifications.Count > 0)
        {
            if (connection.AutoImport)
            {
                await AutoImportAsync(connection, notifications, cancellationToken).ConfigureAwait(false);
            }

            notificationRepository.CreateRange(notifications);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Information(
            "Bank sync for {User} ({Label}): fetched {Fetched}, new {New}",
            connection.CreatedBy,
            connection.Label,
            fetched,
            notifications.Count);

        if (notifications.Count > 0)
        {
            await BankNotificationPublishing.PublishSafelyAsync(publisher, suggester, connection.CreatedBy, notifications, cancellationToken).ConfigureAwait(false);
            await SendEmailAsync(connection, notifications, cancellationToken).ConfigureAwait(false);
        }

        return notifications.Count;
    }

    private async Task RetryHeldAsync(
        BankConnection connection,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var held = await notificationRepository
            .GetAllAsync(new PendingBankNotificationsByConnectionSpecification(connection.CreatedBy, connection.Id, now - HeldLookback, tracking: true), cancellationToken)
            .ConfigureAwait(false);

        foreach (var notification in held)
        {
            var imported = await importer.ImportAsync(connection, notification, null, cancellationToken).ConfigureAwait(false);

            if (!imported.IsSuccess)
            {
                Log.Information(
                    "Pending bank transaction {ExternalId} of {User} is still not imported: {Reason}",
                    notification.ExternalId,
                    connection.CreatedBy,
                    imported.Errors.FirstOrDefault()?.Code);
            }
        }
    }

    private async Task AutoImportAsync(
        BankConnection connection,
        List<BankNotification> notifications,
        CancellationToken cancellationToken)
    {
        foreach (var notification in notifications.Where(n => n.ImportStatus == BankImportStatus.Pending))
        {
            var imported = await importer.ImportAsync(connection, notification, null, cancellationToken).ConfigureAwait(false);

            if (!imported.IsSuccess)
            {
                Log.Information(
                    "Bank transaction {ExternalId} of {User} was not auto-imported: {Reason}",
                    notification.ExternalId,
                    connection.CreatedBy,
                    imported.Errors.FirstOrDefault()?.Code);
            }
        }
    }

    private async Task RepairAttributionAsync(
        string createdBy,
        string label,
        int connectionId,
        List<BankTransaction> candidates,
        CancellationToken cancellationToken)
    {
        var verified = candidates.Where(t => t.Account is not null).Select(StoredId).ToList();

        if (verified.Count == 0)
        {
            return;
        }

        var moved = await notificationRepository
            .ReassignAsync(createdBy, verified, connectionId, BankStrings.Truncate(label, 64), cancellationToken)
            .ConfigureAwait(false);

        if (moved > 0)
        {
            Log.Information("Moved {Count} bank transactions of {User} to the account they belong to ({Label})", moved, createdBy, label);
        }
    }

    private async Task<List<BankTransaction>> FilterNewAsync(
        string createdBy,
        List<BankTransaction> candidates,
        CancellationToken cancellationToken)
    {
        if (candidates.Count == 0)
        {
            return candidates;
        }

        var ids = candidates.Select(t => StoredId(t)).ToList();
        var known = (await notificationRepository
            .GetExternalIdsAsync(new BankNotificationsByExternalIdsSpecification(createdBy, ids), cancellationToken)
            .ConfigureAwait(false)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        return candidates.Where(t => !known.Contains(StoredId(t))).ToList();
    }

    private static IEnumerable<BankTransaction> InAccountCurrency(
        IEnumerable<BankTransaction> transactions,
        string? currency)
        => string.IsNullOrWhiteSpace(currency)
            ? transactions
            : transactions.Select(t => t with { Currency = currency });

    private static string StoredId(BankTransaction transaction)
        => BankStrings.Truncate(transaction.ExternalId, MaxExternalIdLength)!;

    private static BankNotification ToNotification(
        string createdBy,
        string label,
        int? connectionId,
        BankTransaction transaction,
        bool isRead,
        BankImportStatus importStatus)
    {
        var type = BankTransactionClassifier.Classify(transaction.Direction, transaction.Counterparty, transaction.Purpose);

        return new()
        {
            Kind = BankNotificationKind.Transaction,
            Direction = transaction.Direction,
            Type = type,
            AccountLabel = BankStrings.Truncate(label, 64),
            ExternalId = StoredId(transaction),
            Amount = transaction.Amount,
            Currency = BankStrings.Truncate(transaction.Currency, 8),
            Counterparty = BankStrings.Truncate(transaction.Counterparty, 256),
            Purpose = BankStrings.Truncate(transaction.Purpose, 512),
            OccurredAt = transaction.OccurredAt,
            Mcc = transaction.Mcc,
            BalanceAfter = transaction.BalanceAfter,
            IsRead = isRead,
            BankConnectionId = connectionId,
            ImportStatus = type == BankTransactionType.Exchange ? BankImportStatus.None : importStatus,
            CreatedBy = createdBy
        };
    }

    private async Task SendEmailAsync(
        BankConnection connection,
        List<BankNotification> notifications,
        CancellationToken cancellationToken)
    {
        var createdBy = connection.CreatedBy;
        var settings = await userSettingsRepository.GetAsync(createdBy, cancellationToken).ConfigureAwait(false);

        if (settings is not { BankAlertsEmailEnabled: true, EmailNotificationsEnabled: true }
            || string.IsNullOrWhiteSpace(settings.Email))
        {
            return;
        }

        var zone = UserTimeZone.Resolve(settings.TimeZoneId);
        var responses = await notifications.ToResponsesAsync(suggester, null, cancellationToken).ConfigureAwait(false);

        var rows = string.Concat(notifications.Zip(responses, (notification, response) => RenderRow(notification, response, zone)));

        var link = string.IsNullOrWhiteSpace(webUrl.Value.UIUrl)
            ? string.Empty
            : $"<p><a href=\"{WebUtility.HtmlEncode(webUrl.Value.UIUrl.TrimEnd('/'))}/bank\">Open Deed</a> to add a note, tags or a different category.</p>";

        var html = $"""
            <h2>New bank transactions ({WebUtility.HtmlEncode(connection.Label)})</h2>
            <ul style="padding-left:18px">{rows}</ul>
            {link}
            <p style="color:#888;font-size:12px">This is an automated alert from Deed Finance.</p>
            """;

        try
        {
            await emailService.SendAsync(settings.Email, "Deed — New bank transactions", html, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.Error(ex, "Failed to send bank alert e-mail for user {User}", createdBy);
        }
    }

    private static string RenderRow(
        BankNotification notification,
        BankNotificationResponse response,
        TimeZoneInfo zone)
    {
        var incoming = notification.Direction == BankTransactionDirection.Incoming;
        var currency = WebUtility.HtmlEncode(notification.Currency ?? string.Empty);
        var amount = $"{(incoming ? "+" : "-")}{notification.Amount.ToString("N2", CultureInfo.InvariantCulture)} {currency}";
        var time = TimeZoneInfo.ConvertTime(notification.OccurredAt, zone).ToString("dd MMM HH:mm", CultureInfo.InvariantCulture);

        var details = new[]
        {
            time,
            string.IsNullOrWhiteSpace(notification.AccountLabel) ? null : WebUtility.HtmlEncode(notification.AccountLabel),
            notification.BalanceAfter is { } balance ? $"balance {balance.ToString("N2", CultureInfo.InvariantCulture)} {currency}" : null
        }.OfType<string>();

        var status = notification.ImportStatus switch
        {
            BankImportStatus.Imported => "Added to your capital automatically",
            BankImportStatus.Pending when response.SuggestedCategoryName is { } category => $"Waiting for you, suggested category: {WebUtility.HtmlEncode(category)}",
            BankImportStatus.Pending => "Waiting for you",
            _ => null
        };

        return $"<li style=\"margin-bottom:10px\"><strong>{amount}</strong> · {notification.Type.ToLabel()}"
            + $"{(string.IsNullOrWhiteSpace(notification.Counterparty) ? string.Empty : $" {WebUtility.HtmlEncode(notification.Counterparty)}")}<br/>"
            + $"<span style=\"color:#888\">{string.Join(" · ", details)}</span>"
            + $"{(string.IsNullOrWhiteSpace(notification.Purpose) ? string.Empty : $"<br/><span style=\"color:#555\">{WebUtility.HtmlEncode(notification.Purpose)}</span>")}"
            + $"{(status is null ? string.Empty : $"<br/><em style=\"color:#888\">{status}</em>")}</li>";
    }
}
