using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.BankConnections.Specifications;
using Deed.Application.Capitals.Specifications;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.BankConnections.Commands.DisconnectBankConnection;

internal sealed class DisconnectBankConnectionCommandHandler(
    IUser user,
    IBankConnectionRepository connectionRepository,
    IBankAccountRepository accountRepository,
    IBankNotificationRepository notificationRepository,
    ICapitalRepository capitalRepository,
    IUnitOfWork unitOfWork)
    : ICommandHandler<DisconnectBankConnectionCommand>
{
    public async Task<Result> Handle(
        DisconnectBankConnectionCommand command,
        CancellationToken cancellationToken)
    {
        var connection = await connectionRepository
            .GetAsync(new BankConnectionByIdSpecification(command.Id, user.Id, tracking: true), cancellationToken)
            .ConfigureAwait(false);

        if (connection is null)
        {
            return Result.Failure(DomainErrors.Bank.NotConnected);
        }

        var managed = await capitalRepository
            .GetAllAsync(new ManagedCapitalsByConnectionsSpecification(user.Id, [connection.Id], tracking: true), cancellationToken)
            .ConfigureAwait(false);

        foreach (var capital in managed)
        {
            capital.IsManaged = false;
        }

        var accounts = (await accountRepository
            .GetAllAsync(new BankAccountsByUserSpecification(user.Id, tracking: true), cancellationToken)
            .ConfigureAwait(false))
            .Where(a => a.SourceConnectionId == connection.Id)
            .ToList();

        foreach (var account in accounts)
        {
            accountRepository.Delete(account);
        }

        connectionRepository.Delete(connection);

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var removed = await notificationRepository
            .DeleteByConnectionsAsync(user.Id, [connection.Id], cancellationToken)
            .ConfigureAwait(false);

        Log.Information(
            "Bank connection {Connection} ({Label}) unlinked for {User}: {Capitals} capital(s) kept, {Transactions} stored transaction(s) removed",
            connection.Id,
            connection.Label,
            user.Id,
            managed.Count(),
            removed);

        return Result.Success();
    }
}
