using Deed.Application.Abstractions.Messaging;
using Deed.Application.BankNotifications.Import;
using Deed.Domain.Enums;
using Deed.Domain.Results;

namespace Deed.Application.BankNotifications.Commands.ImportAsDebt;

internal sealed class ImportBankNotificationAsDebtCommandHandler(
    BankNotificationConverter converter,
    IBankDebtImporter importer)
    : ICommandHandler<ImportBankNotificationAsDebtCommand, int>
{
    public async Task<Result<int>> Handle(
        ImportBankNotificationAsDebtCommand command,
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

        var applied = await importer.ImportAsync(connection, notification, cancellationToken).ConfigureAwait(false);

        return await converter
            .FinishAsync(
                loaded.Value,
                applied,
                ruleText.Value,
                command.ConvertPast,
                new BankRuleTarget(BankRuleAction.Debt),
                (other, candidate) => importer.ImportAsync(other, candidate, cancellationToken),
                cancellationToken)
            .ConfigureAwait(false);
    }
}
