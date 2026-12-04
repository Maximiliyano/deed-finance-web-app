using Deed.Application.Abstractions.Services;
using Deed.Application.Abstractions.Settings;
using Deed.Application.BankConnections.Service;
using Deed.Application.BankNotifications.Import;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using Microsoft.Extensions.Options;

namespace Deed.Tests.Unit.BankConnections.Services;

internal sealed record BankServiceGraph(
    BankTransactionSyncService Sync,
    BankBackfillService Backfill,
    BankNotificationIngestor Ingestor)
{
    internal static BankServiceGraph Create(
        IBankConnectionRepository connectionRepository,
        IBankNotificationRepository notificationRepository,
        IUserSettingsRepository userSettingsRepository,
        IEnumerable<IBankStatementProvider> providers,
        IBankTransactionImporter importer,
        ITokenProtector tokenProtector,
        IEmailService emailService,
        IBankNotificationPublisher publisher,
        IDateTimeProvider dateTimeProvider,
        IUnitOfWork unitOfWork,
        IBankCategorySuggester suggester,
        IManagedCapitalBalanceAligner balanceAligner,
        IBankHistoryCapitalImporter historyImporter,
        IMonobankWebhookRegistrar webhookRegistrar)
    {
        var gateway = new BankConnectionGateway(providers, notificationRepository, publisher, suggester, unitOfWork, dateTimeProvider);
        var ingestor = new BankNotificationIngestor(
            notificationRepository, userSettingsRepository, importer, emailService, publisher, suggester, unitOfWork, dateTimeProvider, historyImporter,
            Options.Create(new WebUrlSettings { UIUrl = "https://deed.example", AllowedHeaders = [], AllowedMethods = [] }));
        var backfill = new BankBackfillService(connectionRepository, notificationRepository, gateway, ingestor, tokenProtector, dateTimeProvider, unitOfWork);
        var sync = new BankTransactionSyncService(connectionRepository, gateway, ingestor, tokenProtector, dateTimeProvider, unitOfWork, balanceAligner, webhookRegistrar);

        return new BankServiceGraph(sync, backfill, ingestor);
    }
}
