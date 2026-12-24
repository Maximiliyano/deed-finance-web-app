using Deed.Application.Abstractions.Messaging;
using Deed.Application.BankNotifications.Import;
using Deed.Domain.Enums;
using Deed.Domain.Results;

namespace Deed.Application.BankNotifications.Commands.ImportAsTransfer;

internal sealed class ImportBankNotificationAsTransferCommandHandler(
    BankNotificationConverter converter,
    IBankTransferImporter importer)
    : ICommandHandler<ImportBankNotificationAsTransferCommand, int>
{
    public async Task<Result<int>> Handle(
        ImportBankNotificationAsTransferCommand command,
        CancellationToken cancellationToken)
    {
        var loaded = await converter.LoadAsync(command.Id, cancellationToken).ConfigureAwait(false);

        if (!loaded.IsSuccess)
        {
            return Result.Failure<int>(loaded.Errors);
        }

        var (notification, connection) = loaded.Value;
        var ruleText = BankNotificationConverter.ResolveRuleText(notification, command.RememberRule, null);

        if (!ruleText.IsSuccess)
        {
            return Result.Failure<int>(ruleText.Errors);
        }

        var applied = await importer
            .ImportAsync(connection, notification, command.CapitalId, command.Amount, cancellationToken)
            .ConfigureAwait(false);

        return await converter
            .FinishAsync(
                loaded.Value,
                applied,
                ruleText.Value,
                command.ConvertPast,
                new BankRuleTarget(BankRuleAction.OwnAccount, CapitalId: command.CapitalId),
                (other, candidate) => importer.ImportAsync(other, candidate, command.CapitalId, null, cancellationToken),
                cancellationToken)
            .ConfigureAwait(false);
    }
}
