using Deed.Application.BankNotifications.Specifications;
using Deed.Application.Capitals.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Repositories;
using Serilog;

namespace Deed.Application.BankConnections.Service;

internal sealed class ManagedCapitalBalanceAligner(
    ICapitalRepository capitalRepository,
    IBankNotificationRepository notificationRepository)
    : IManagedCapitalBalanceAligner
{
    public async Task<bool> AlignAsync(
        BankConnection connection,
        decimal bankBalance,
        CancellationToken cancellationToken)
    {
        if (connection.CapitalId is null)
        {
            return false;
        }

        var capital = await capitalRepository
            .GetAsync(new ManagedCapitalByConnectionSpecification(connection.Id, connection.CreatedBy, tracking: true), cancellationToken)
            .ConfigureAwait(false);

        if (capital is null || capital.Balance == bankBalance)
        {
            return false;
        }

        var pending = await notificationRepository
            .CountAsync(new PendingBankNotificationsByConnectionSpecification(connection.CreatedBy, connection.Id), cancellationToken)
            .ConfigureAwait(false);

        if (pending > 0)
        {
            return false;
        }

        Log.Information(
            "Managed capital {Capital} of {User} aligned to the bank balance: {Previous} -> {Balance}",
            capital.Id,
            connection.CreatedBy,
            capital.Balance,
            bankBalance);

        capital.Balance = bankBalance;

        return true;
    }
}
