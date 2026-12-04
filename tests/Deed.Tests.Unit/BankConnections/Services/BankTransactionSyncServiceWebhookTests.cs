using Deed.Application.Abstractions.Services;
using Deed.Application.BankConnections.Service;
using Deed.Application.BankConnections.Specifications;
using Deed.Application.BankNotifications.Import;
using Deed.Application.BankNotifications.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.BankConnections.Services;

public sealed class BankTransactionSyncServiceWebhookTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);

    private readonly IBankConnectionRepository _connectionsMock = Substitute.For<IBankConnectionRepository>();
    private readonly IBankNotificationRepository _notificationsMock = Substitute.For<IBankNotificationRepository>();
    private readonly IMonobankService _bankMock = Substitute.For<IMonobankService>();
    private readonly IUserSettingsRepository _settingsMock = Substitute.For<IUserSettingsRepository>();
    private readonly ITokenProtector _protectorMock = Substitute.For<ITokenProtector>();
    private readonly IUnitOfWork _unitOfWorkMock = Substitute.For<IUnitOfWork>();
    private readonly IManagedCapitalBalanceAligner _alignerMock = Substitute.For<IManagedCapitalBalanceAligner>();
    private readonly IMonobankWebhookRegistrar _webhookMock = Substitute.For<IMonobankWebhookRegistrar>();

    private readonly BankTransactionSyncService _service;
    private readonly BankConnection _connection;

    public BankTransactionSyncServiceWebhookTests()
    {
        var clock = Substitute.For<IDateTimeProvider>();
        clock.UtcNow.Returns(Now);
        _bankMock.Provider.Returns(BankProvider.Monobank);
        _protectorMock.Unprotect("enc").Returns("token");
        _webhookMock.IsEnabled.Returns(true);
        _webhookMock.FallbackSyncInterval.Returns(TimeSpan.FromMinutes(30));

        _connection = new BankConnection(1)
        {
            Provider = BankProvider.Monobank,
            EncryptedToken = "enc",
            AccountIban = "UA213223130000026007233566001",
            ProviderAccountId = "acc-1",
            Currency = "UAH",
            Status = BankConnectionStatus.Active,
            LastSyncAt = Now.AddMinutes(-10),
            CreatedAt = Now.AddDays(-1),
            CreatedBy = "owner"
        };

        _connectionsMock
            .GetAllAsync(Arg.Any<ActiveBankConnectionsSpecification>(), Arg.Any<CancellationToken>())
            .Returns([_connection]);
        _notificationsMock
            .GetExternalIdsAsync(Arg.Any<BankNotificationsByExternalIdsSpecification>(), Arg.Any<CancellationToken>())
            .Returns(new List<string>());
        _bankMock
            .GetTransactionsAsync("token", "acc-1", Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success<IReadOnlyList<BankTransaction>>([]));

        _service = BankServiceGraph.Create(
            _connectionsMock, _notificationsMock, _settingsMock, [_bankMock], Substitute.For<IBankTransactionImporter>(),
            _protectorMock, Substitute.For<IEmailService>(), Substitute.For<IBankNotificationPublisher>(), clock, _unitOfWorkMock,
            Substitute.For<IBankCategorySuggester>(), _alignerMock, Substitute.For<IBankHistoryCapitalImporter>(), _webhookMock).Sync;
    }

    [Fact]
    public async Task SyncAsync_WebhookConnectionPolledTenMinutesAgo_IsSkipped()
    {
        // Arrange
        _connection.WebhookKey = "key";

        // Act
        await _service.SyncAsync(CancellationToken.None);

        // Assert
        await PolledTimes(0);
    }

    [Fact]
    public async Task SyncAsync_WebhookConnectionPolledAnHourAgo_IsPolledAsAFallback()
    {
        // Arrange
        _connection.WebhookKey = "key";
        _connection.LastSyncAt = Now.AddMinutes(-31);

        // Act
        await _service.SyncAsync(CancellationToken.None);

        // Assert
        await PolledTimes(1);
        _connection.LastSyncAt.Should().Be(Now);
    }

    [Fact]
    public async Task SyncAsync_WebhookTurnedOffOnTheServer_KeepsPollingEveryRun()
    {
        // Arrange
        _connection.WebhookKey = "key";
        _webhookMock.IsEnabled.Returns(false);

        // Act
        await _service.SyncAsync(CancellationToken.None);

        // Assert
        await PolledTimes(1);
    }

    [Fact]
    public async Task SyncAsync_ConnectionWithoutWebhook_IsPolledEveryRun()
    {
        // Act
        await _service.SyncAsync(CancellationToken.None);

        // Assert
        await PolledTimes(1);
    }

    [Fact]
    public async Task SyncAsync_MonobankConnectionWithoutKey_TriesToRegisterTheWebhookAfterThePoll()
    {
        // Act
        await _service.SyncAsync(CancellationToken.None);

        // Assert
        await _webhookMock.Received(1).RegisterAsync(_connection, "token", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SyncAsync_ConnectionAlreadyHasAKey_DoesNotRegisterAgain()
    {
        // Arrange
        _connection.WebhookKey = "key";
        _connection.LastSyncAt = Now.AddMinutes(-31);

        // Act
        await _service.SyncAsync(CancellationToken.None);

        // Assert
        await _webhookMock.DidNotReceive().RegisterAsync(Arg.Any<BankConnection>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SyncAsync_PollFails_DoesNotRegisterTheWebhook()
    {
        // Arrange
        _bankMock
            .GetTransactionsAsync("token", "acc-1", Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure<IReadOnlyList<BankTransaction>>(Deed.Domain.Errors.DomainErrors.Bank.RateLimited));

        // Act
        await _service.SyncAsync(CancellationToken.None);

        // Assert
        await _webhookMock.DidNotReceive().RegisterAsync(Arg.Any<BankConnection>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ImportLiveAsync_NewTransaction_StoresItWithoutTouchingTheSyncTime()
    {
        // Arrange
        var transaction = new BankTransaction("mono:tx1", BankTransactionDirection.Outgoing, 150m, "UAH", "Silpo", null, Now.AddSeconds(-5), 5411, 900m);

        // Act
        var created = await _service.ImportLiveAsync(_connection, [transaction], CancellationToken.None);

        // Assert
        created.Should().Be(1);
        _connection.LastSyncAt.Should().Be(Now.AddMinutes(-10));
        _notificationsMock.Received(1).CreateRange(Arg.Is<IEnumerable<BankNotification>>(items =>
            items.Single().ExternalId == "mono:tx1"
            && items.Single().CreatedBy == "owner"
            && items.Single().Amount == 150m
            && items.Single().Mcc == 5411
            && items.Single().BalanceAfter == 900m));
        await _unitOfWorkMock.Received().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ImportLiveAsync_AlreadyStoredTransaction_CreatesNothing()
    {
        // Arrange
        _notificationsMock
            .GetExternalIdsAsync(Arg.Any<BankNotificationsByExternalIdsSpecification>(), Arg.Any<CancellationToken>())
            .Returns(new List<string> { "mono:tx1" });
        var transaction = new BankTransaction("mono:tx1", BankTransactionDirection.Outgoing, 150m, "UAH", "Silpo", null, Now.AddSeconds(-5));

        // Act
        var created = await _service.ImportLiveAsync(_connection, [transaction], CancellationToken.None);

        // Assert
        created.Should().Be(0);
        _notificationsMock.DidNotReceive().CreateRange(Arg.Any<IEnumerable<BankNotification>>());
    }

    [Fact]
    public async Task ImportLiveAsync_TransactionInOtherCurrency_IsStoredInTheAccountCurrency()
    {
        // Arrange
        var transaction = new BankTransaction("mono:tx2", BankTransactionDirection.Outgoing, 382m, "EUR", "Shop", null, Now.AddSeconds(-5));

        // Act
        await _service.ImportLiveAsync(_connection, [transaction], CancellationToken.None);

        // Assert
        _notificationsMock.Received(1).CreateRange(Arg.Is<IEnumerable<BankNotification>>(items => items.Single().Currency == "UAH"));
    }

    [Fact]
    public async Task ImportLiveAsync_LinkedCapitalAndBalance_AlignsTheManagedCapital()
    {
        // Arrange
        _connection.CapitalId = 5;
        var transaction = new BankTransaction("mono:tx3", BankTransactionDirection.Incoming, 100m, "UAH", "John", null, Now.AddSeconds(-5), null, 1234.56m);

        // Act
        await _service.ImportLiveAsync(_connection, [transaction], CancellationToken.None);

        // Assert
        await _alignerMock.Received(1).AlignAsync(_connection, 1234.56m, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ImportLiveAsync_NoLinkedCapital_DoesNotAlignAnyBalance()
    {
        // Arrange
        var transaction = new BankTransaction("mono:tx4", BankTransactionDirection.Incoming, 100m, "UAH", "John", null, Now.AddSeconds(-5), null, 50m);

        // Act
        await _service.ImportLiveAsync(_connection, [transaction], CancellationToken.None);

        // Assert
        await _alignerMock.DidNotReceive().AlignAsync(Arg.Any<BankConnection>(), Arg.Any<decimal>(), Arg.Any<CancellationToken>());
    }

    private async Task PolledTimes(int times)
        => await _bankMock.Received(times).GetTransactionsAsync(
            "token", "acc-1", Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
}
