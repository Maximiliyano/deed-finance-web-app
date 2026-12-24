using Deed.Application.Abstractions.Messaging;
using Deed.Application.BankNotifications.Import;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Results;

namespace Deed.Application.BankNotifications.Commands.ImportAsCategory;

internal sealed class ImportBankNotificationAsCategoryCommandHandler(
    BankNotificationConverter converter,
    BankCountedRecords records,
    IBankTransactionImporter importer)
    : ICommandHandler<ImportBankNotificationAsCategoryCommand, int>
{
    public async Task<Result<int>> Handle(
        ImportBankNotificationAsCategoryCommand command,
        CancellationToken cancellationToken)
    {
        var loaded = await converter.LoadAsync(command.Id, cancellationToken).ConfigureAwait(false);

        if (!loaded.IsSuccess)
        {
            return Result.Failure<int>(loaded.Errors);
        }

        var (notification, connection) = loaded.Value;
        var category = await converter.CheckCategoryAsync(command.CategoryId, notification, cancellationToken).ConfigureAwait(false);

        if (!category.IsSuccess)
        {
            return Result.Failure<int>(category.Errors);
        }

        var ruleText = BankNotificationConverter.ResolveRuleText(notification, command.RememberRule, command.RuleText);

        if (!ruleText.IsSuccess)
        {
            return Result.Failure<int>(ruleText.Errors);
        }

        var applied = await ApplyAsync(connection, notification, command.CategoryId, cancellationToken).ConfigureAwait(false);

        return await converter
            .FinishAsync(
                loaded.Value,
                applied,
                ruleText.Value,
                command.ConvertPast,
                new BankRuleTarget(BankRuleAction.Category, CategoryId: command.CategoryId),
                (other, candidate) => ApplyAsync(other, candidate, command.CategoryId, cancellationToken),
                cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<Result> ApplyAsync(
        BankConnection connection,
        BankNotification notification,
        int categoryId,
        CancellationToken cancellationToken)
    {
        if (notification.ImportStatus == BankImportStatus.Pending)
        {
            return await importer.ImportAsync(connection, notification, categoryId, cancellationToken).ConfigureAwait(false);
        }

        if (notification.ImportStatus != BankImportStatus.Imported)
        {
            return Result.Failure(DomainErrors.Bank.NotPending);
        }

        if (connection.CapitalId is not { } capitalId)
        {
            return Result.Failure(DomainErrors.Bank.CapitalNotLinked);
        }

        return await records.ChangeCategoryAsync(notification, capitalId, categoryId, cancellationToken).ConfigureAwait(false)
            ? Result.Success()
            : Result.Failure(DomainErrors.Bank.NotConvertible);
    }
}
