using Deed.Application.Abstractions.Messaging;
using Deed.Application.BankNotifications.Import;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;

namespace Deed.Application.BankNotifications.Commands.Import;

internal sealed class ImportBankNotificationCommandHandler(
    BankNotificationConverter converter,
    IBankTransactionImporter importer,
    IUnitOfWork unitOfWork)
    : ICommandHandler<ImportBankNotificationCommand>
{
    public async Task<Result> Handle(
        ImportBankNotificationCommand command,
        CancellationToken cancellationToken)
    {
        var loaded = await converter.LoadAsync(command.Id, cancellationToken).ConfigureAwait(false);

        if (!loaded.IsSuccess)
        {
            return Result.Failure(loaded.Errors);
        }

        var (notification, connection) = loaded.Value;

        if (notification.ImportStatus != BankImportStatus.Pending)
        {
            return Result.Failure(DomainErrors.Bank.NotPending);
        }

        if (command.CategoryId is { } categoryId)
        {
            var category = await converter.CheckCategoryAsync(categoryId, notification, cancellationToken).ConfigureAwait(false);

            if (!category.IsSuccess)
            {
                return category;
            }
        }

        notification.SkipAutomation = true;

        var imported = await importer.ImportAsync(connection, notification, command.CategoryId, cancellationToken).ConfigureAwait(false);

        if (!imported.IsSuccess)
        {
            return imported;
        }

        notification.IsRead = true;

        await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}
