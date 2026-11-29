using Deed.Application.Abstractions.Settings;
using Deed.Application.BankConnections.Statements;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Search;
using MailKit.Security;
using MimeKit;
using Microsoft.Extensions.Options;
using Serilog;

namespace Deed.Infrastructure.BackgroundJobs.StatementMailSync;

internal sealed class StatementMailSyncService(
    IOptions<StatementMailSettings> options,
    IStatementMailImportService importService) : IStatementMailSyncService
{
    private static readonly SemaphoreSlim Gate = new(1, 1);

    public async Task<StatementMailPollResult> PollAsync(IReadOnlySet<string>? keys, CancellationToken cancellationToken)
    {
        var settings = options.Value;

        if (!settings.IsEnabled)
        {
            return StatementMailPollResult.Empty;
        }

        await Gate.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            return await PollMailboxAsync(settings, keys, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            Gate.Release();
        }
    }

    private async Task<StatementMailPollResult> PollMailboxAsync(StatementMailSettings settings, IReadOnlySet<string>? keys, CancellationToken cancellationToken)
    {
        using var client = new ImapClient();

        await client
            .ConnectAsync(settings.Host, settings.Port, settings.UseSsl ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTlsWhenAvailable, cancellationToken)
            .ConfigureAwait(false);

        await client.AuthenticateAsync(settings.UserName, settings.Password, cancellationToken).ConfigureAwait(false);

        var inbox = await client.GetFolderAsync(settings.Folder, cancellationToken).ConfigureAwait(false);

        await inbox.OpenAsync(FolderAccess.ReadWrite, cancellationToken).ConfigureAwait(false);

        var unseen = await inbox.SearchAsync(SearchQuery.NotSeen, cancellationToken).ConfigureAwait(false);

        var handled = 0;
        var processedCount = 0;
        var created = 0;
        var skipped = 0;
        IMailFolder? processed = null;

        foreach (var uid in unseen)
        {
            if (handled >= settings.MaxMessagesPerRun)
            {
                break;
            }

            if (keys is not null && !await IsAddressedToAsync(inbox, uid, settings, keys, cancellationToken).ConfigureAwait(false))
            {
                skipped++;

                continue;
            }

            handled++;

            processed ??= await EnsureFolderAsync(client, settings.ProcessedFolder, cancellationToken).ConfigureAwait(false);

            var count = await ProcessAsync(inbox, processed, uid, settings, cancellationToken).ConfigureAwait(false);

            if (count is { } newTransactions)
            {
                processedCount++;
                created += newTransactions;
            }
        }

        await client.DisconnectAsync(true, cancellationToken).ConfigureAwait(false);

        return new StatementMailPollResult(unseen.Count, processedCount, created, skipped);
    }

    private static async Task<bool> IsAddressedToAsync(IMailFolder inbox, UniqueId uid, StatementMailSettings settings, IReadOnlySet<string> keys, CancellationToken cancellationToken)
    {
        try
        {
            var headers = await inbox.GetHeadersAsync(uid, cancellationToken).ConfigureAwait(false);

            using var message = new MimeMessage(headers);

            return StatementMailRouting.IsAddressedTo(StatementMailMapper.Recipients(message), settings.Address, keys);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.Error(ex, "Statement mail {Uid} headers could not be read, it is left in the mailbox", uid);

            return false;
        }
    }

    private async Task<int?> ProcessAsync(IMailFolder inbox, IMailFolder processed, UniqueId uid, StatementMailSettings settings, CancellationToken cancellationToken)
    {
        try
        {
            var message = await inbox.GetMessageAsync(uid, cancellationToken).ConfigureAwait(false);

            var result = await importService
                .ImportAsync(StatementMailMapper.Map(message, settings.MaxAttachmentBytes), cancellationToken)
                .ConfigureAwait(false);

            Log.Information("Statement mail \"{Subject}\" handled: {Outcome}, {Created} new transaction(s)", message.Subject, result.Outcome, result.Created);

            await inbox.AddFlagsAsync(uid, MessageFlags.Seen, true, cancellationToken).ConfigureAwait(false);
            await inbox.MoveToAsync(uid, processed, cancellationToken).ConfigureAwait(false);

            return result.Created;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.Error(ex, "Statement mail {Uid} failed and stays in the mailbox for the next run", uid);

            return null;
        }
    }

    private static async Task<IMailFolder> EnsureFolderAsync(ImapClient client, string name, CancellationToken cancellationToken)
    {
        var root = client.GetFolder(client.PersonalNamespaces[0]);

        try
        {
            return await root.GetSubfolderAsync(name, cancellationToken).ConfigureAwait(false);
        }
        catch (FolderNotFoundException)
        {
            return await root.CreateAsync(name, true, cancellationToken).ConfigureAwait(false);
        }
    }
}
