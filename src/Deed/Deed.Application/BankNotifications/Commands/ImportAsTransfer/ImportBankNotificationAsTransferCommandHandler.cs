using Deed.Application.Abstractions.Messaging;
using Deed.Application.Auth;
using Deed.Application.BankConnections.Specifications;
using Deed.Application.BankNotifications.Import;
using Deed.Application.BankNotifications.Specifications;
using Deed.Application.BankRules;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Application.BankNotifications.Commands.ImportAsTransfer;

internal sealed class ImportBankNotificationAsTransferCommandHandler(
    IUser user,
    IBankNotificationRepository notificationRepository,
    IBankConnectionRepository connectionRepository,
    IBankTransferImporter importer,
    BankRuleManager rules,
    IUnitOfWork unitOfWork)
    : ICommandHandler<ImportBankNotificationAsTransferCommand, int>
{
    public async Task<Result<int>> Handle(
        ImportBankNotificationAsTransferCommand command,
        CancellationToken cancellationToken)
    {
        var notification = await notificationRepository
            .GetAsync(new BankNotificationsByUserSpecification(user.Id, ids: [command.Id], tracking: true), cancellationToken)
            .ConfigureAwait(false);

        if (notification is null)
        {
            return Result.Failure<int>(DomainErrors.General.NotFound(nameof(notification)));
        }

        if (notification.BankConnectionId is not { } connectionId)
        {
            return Result.Failure<int>(DomainErrors.Bank.CapitalNotLinked);
        }

        var connection = await connectionRepository
            .GetAsync(new BankConnectionByIdSpecification(connectionId, user.Id), cancellationToken)
            .ConfigureAwait(false);

        if (connection is null || connection.IsExcluded)
        {
            return Result.Failure<int>(DomainErrors.Bank.NotConnected);
        }

        var counterparty = command.RememberRule ? BankRuleManager.NameOf(notification) : null;

        if (command.RememberRule && counterparty is null)
        {
            return Result.Failure<int>(DomainErrors.Bank.RuleNeedsCounterparty);
        }

        var imported = await importer
            .ImportAsync(connection, notification, command.CapitalId, command.Amount, cancellationToken)
            .ConfigureAwait(false);

        if (!imported.IsSuccess)
        {
            return Result.Failure<int>(imported.Errors);
        }

        notification.IsRead = true;

        var converted = 1;

        if (counterparty is not null)
        {
            await rules.SaveAsync(counterparty, notification.Direction, BankRuleAction.OwnAccount, command.CapitalId, null, cancellationToken).ConfigureAwait(false);

            if (command.ConvertPast)
            {
                converted += await rules
                    .ConvertPastAsync(
                        notification,
                        counterparty,
                        async (other, candidate) => (await importer.ImportAsync(other, candidate, command.CapitalId, null, cancellationToken).ConfigureAwait(false)).IsSuccess,
                        cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Log.Information("Bank transaction {ExternalId} of {User} imported as a transfer, {Count} converted in total", notification.ExternalId, user.Id, converted);

        return Result.Success(converted);
    }
}
