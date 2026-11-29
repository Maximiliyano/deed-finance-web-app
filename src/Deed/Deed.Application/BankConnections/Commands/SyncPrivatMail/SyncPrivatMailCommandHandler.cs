using Deed.Application.Abstractions.Messaging;
using Deed.Application.Abstractions.Settings;
using Deed.Application.Auth;
using Deed.Application.BankConnections.Specifications;
using Deed.Application.BankConnections.Statements;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Microsoft.Extensions.Options;
using Serilog;

namespace Deed.Application.BankConnections.Commands.SyncPrivatMail;

internal sealed class SyncPrivatMailCommandHandler(
    IUser user,
    IBankConnectionRepository repository,
    IOptions<StatementMailSettings> options,
    IStatementMailSyncService syncService)
    : ICommandHandler<SyncPrivatMailCommand, int>
{
    public async Task<Result<int>> Handle(SyncPrivatMailCommand command, CancellationToken cancellationToken)
    {
        if (!options.Value.IsEnabled)
        {
            return Result.Failure<int>(DomainErrors.Bank.MailNotConfigured);
        }

        var connections = await repository
            .GetAllAsync(new ActiveBankConnectionsSpecification(user.Id, provider: BankProvider.PrivatMail), cancellationToken)
            .ConfigureAwait(false);

        var keys = connections
            .Select(c => c.ProviderAccountId)
            .Where(key => !string.IsNullOrWhiteSpace(key))
            .Select(key => key!)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (keys.Count == 0)
        {
            return Result.Failure<int>(DomainErrors.Bank.MailNotConnected);
        }

        try
        {
            var result = await syncService.PollAsync(keys, cancellationToken).ConfigureAwait(false);

            return Result.Success(result.Created);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Log.Error(ex, "Statement mailbox could not be checked for {User}", user.Id);

            return Result.Failure<int>(DomainErrors.Bank.MailSyncFailed);
        }
    }
}
