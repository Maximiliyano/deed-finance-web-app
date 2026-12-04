using Deed.Application.BankNotifications.Specifications;
using Deed.Application.Capitals.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;
using Serilog;

namespace Deed.Application.BankNotifications.Import;

internal sealed class BankHistoryCapitalImporter(
    ICapitalRepository capitalRepository,
    IBankNotificationRepository notificationRepository,
    IExpenseRepository expenseRepository,
    IIncomeRepository incomeRepository,
    ITransferRepository transferRepository,
    IBankCategorySuggester suggester,
    IUnitOfWork unitOfWork)
    : IBankHistoryCapitalImporter
{
    private const int BatchSize = 200;

    public async Task<BankHistoryImportResult> ImportAsync(
        BankConnection connection,
        DateTimeOffset? from,
        bool includePending,
        CancellationToken cancellationToken)
    {
        if (connection.CapitalId is not { } capitalId)
        {
            return BankHistoryImportResult.Empty;
        }

        var capital = await capitalRepository
            .GetAsync(new CapitalByIdSpecification(capitalId, connection.CreatedBy), cancellationToken)
            .ConfigureAwait(false);

        if (capital is not { IsManaged: true })
        {
            return BankHistoryImportResult.Empty;
        }

        var notifications = (await notificationRepository
            .GetAllAsync(new BankHistoryImportNotificationsSpecification(connection.CreatedBy, connection.Id, from, includePending), cancellationToken)
            .ConfigureAwait(false)).ToList();

        if (notifications.Count == 0)
        {
            return BankHistoryImportResult.Empty;
        }

        var recorded = new HashSet<string>(
            await expenseRepository.GetBankExternalIdsAsync(capital.Id, cancellationToken).ConfigureAwait(false),
            StringComparer.Ordinal);
        recorded.UnionWith(await incomeRepository.GetBankExternalIdsAsync(capital.Id, cancellationToken).ConfigureAwait(false));
        recorded.UnionWith(await transferRepository.GetBankExternalIdsAsync(capital.Id, cancellationToken).ConfigureAwait(false));

        var imported = 0;
        var skipped = 0;

        foreach (var batch in notifications.Chunk(BatchSize))
        {
            foreach (var notification in batch)
            {
                if (recorded.Contains(notification.ExternalId))
                {
                    notification.ImportStatus = BankImportStatus.Imported;
                    skipped++;

                    continue;
                }

                if (await ProcessAsync(connection, capital, notification, cancellationToken).ConfigureAwait(false))
                {
                    imported++;
                }
                else
                {
                    skipped++;
                }
            }

            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        var result = new BankHistoryImportResult(imported, skipped);

        Log.Information(
            "Bank history of {User} ({Label}) added to capital {Capital}: {Imported} imported, {Skipped} left staged",
            connection.CreatedBy,
            connection.Label,
            capital.Id,
            result.Imported,
            result.Skipped);

        return result;
    }

    private async Task<bool> ProcessAsync(
        BankConnection connection,
        Capital capital,
        BankNotification notification,
        CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<CurrencyType>(notification.Currency, true, out var currency) || currency != capital.Currency)
        {
            return false;
        }

        var outgoing = notification.Direction == BankTransactionDirection.Outgoing;

        if (outgoing && capital.OnlyForSavings)
        {
            return false;
        }

        var categoryId = (await suggester.SuggestAsync(notification, cancellationToken).ConfigureAwait(false))?.Id
            ?? (outgoing ? connection.ExpenseCategoryId : connection.IncomeCategoryId)
            ?? (await suggester.FallbackAsync(notification, cancellationToken).ConfigureAwait(false))?.Id;

        if (categoryId is null)
        {
            return false;
        }

        CreateRecord(notification, capital, categoryId.Value);

        notification.ImportStatus = BankImportStatus.Imported;

        return true;
    }

    private void CreateRecord(
        BankNotification notification,
        Capital capital,
        int categoryId)
    {
        var purpose = BankTransactionImporter.BuildPurpose(notification);

        if (notification.Direction == BankTransactionDirection.Outgoing)
        {
            expenseRepository.Create(new Expense
            {
                Amount = notification.Amount,
                PaymentDate = notification.OccurredAt,
                CategoryId = categoryId,
                CapitalId = capital.Id,
                Purpose = purpose,
                BankExternalId = notification.ExternalId,
                CreatedBy = notification.CreatedBy
            });

            return;
        }

        incomeRepository.Create(new Income
        {
            Amount = notification.Amount,
            PaymentDate = notification.OccurredAt,
            CategoryId = categoryId,
            CapitalId = capital.Id,
            Purpose = purpose,
            BankExternalId = notification.ExternalId,
            CreatedBy = notification.CreatedBy
        });
    }
}
