using Deed.Application.Abstractions.Messaging;
using Deed.Application.BankConnections.Service;
using Deed.Application.BankConnections.Specifications;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.BankConnections.Commands.ReceiveMonobankWebhook;

internal sealed class ReceiveMonobankWebhookCommandHandler(
    IBankConnectionRepository repository,
    IMonobankService monobank,
    IBankTransactionSyncService syncService)
    : ICommandHandler<ReceiveMonobankWebhookCommand>
{
    public async Task<Result> Handle(
        ReceiveMonobankWebhookCommand command,
        CancellationToken cancellationToken)
    {
        var connections = (await repository
            .GetAllAsync(new MonobankConnectionsByWebhookKeySpecification(command.Key), cancellationToken)
            .ConfigureAwait(false))
            .Where(c => string.Equals(c.WebhookKey, command.Key, StringComparison.Ordinal))
            .ToList();

        if (connections.Count == 0)
        {
            return Result.Failure(DomainErrors.Bank.WebhookUnknown);
        }

        var webhook = monobank.ParseWebhook(command.Payload);

        if (webhook is null)
        {
            return Result.Success();
        }

        var connection = connections.FirstOrDefault(c =>
            c.Status == BankConnectionStatus.Active
            && !c.IsExcluded
            && string.Equals(c.ProviderAccountId, webhook.Account, StringComparison.Ordinal));

        if (connection is null)
        {
            return Result.Success();
        }

        var created = await syncService.ImportLiveAsync(connection, [webhook.Transaction], cancellationToken).ConfigureAwait(false);

        Log.Information("Monobank webhook for {User} ({Label}): new {New}", connection.CreatedBy, connection.Label, created);

        return Result.Success();
    }
}
