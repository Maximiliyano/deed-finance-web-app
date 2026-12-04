using Deed.Application.Abstractions.Services;
using Deed.Application.BankConnections.Service;
using Deed.Application.BankNotifications.Import;
using Deed.Application.BankNotifications.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using FluentAssertions;
using NSubstitute;
using UserSettingsEntity = Deed.Domain.Entities.UserSettings;

namespace Deed.Tests.Unit.BankConnections.Services;

public sealed class BankAlertEmailTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);

    private readonly IBankNotificationRepository _notifications = Substitute.For<IBankNotificationRepository>();
    private readonly IUserSettingsRepository _settings = Substitute.For<IUserSettingsRepository>();
    private readonly IBankTransactionImporter _importer = Substitute.For<IBankTransactionImporter>();
    private readonly IEmailService _email = Substitute.For<IEmailService>();
    private readonly IBankCategorySuggester _suggester = Substitute.For<IBankCategorySuggester>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
    private readonly BankTransactionSyncService _service;
    private readonly BankConnection _connection;
    private readonly UserSettingsEntity _userSettings = new()
    {
        Email = "owner@example.com",
        EmailNotificationsEnabled = true,
        BankAlertsEmailEnabled = true,
        TimeZoneId = "Europe/Kyiv",
        CreatedBy = "owner"
    };

    private string? _body;

    public BankAlertEmailTests()
    {
        _clock.UtcNow.Returns(Now);
        _connection = new BankConnection(1)
        {
            Provider = BankProvider.Monobank,
            EncryptedToken = "enc",
            AccountIban = "UA1",
            ProviderAccountId = "acc",
            Label = "Mono black",
            Currency = "UAH",
            Status = BankConnectionStatus.Active,
            LastSyncAt = Now.AddMinutes(-5),
            CreatedAt = Now.AddDays(-1),
            CreatedBy = "owner"
        };

        _notifications
            .GetExternalIdsAsync(Arg.Any<BankNotificationsByExternalIdsSpecification>(), Arg.Any<CancellationToken>())
            .Returns(new List<string>());
        _settings.GetAsync("owner", Arg.Any<CancellationToken>()).Returns(_userSettings);
        _importer
            .ImportAsync(Arg.Any<BankConnection>(), Arg.Any<BankNotification>(), Arg.Any<int?>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                call.Arg<BankNotification>().ImportStatus = BankImportStatus.Imported;

                return Result.Success();
            });
        _email
            .SendAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Do<string>(body => _body = body), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        _service = BankServiceGraph.Create(
            Substitute.For<IBankConnectionRepository>(), _notifications, _settings, [], _importer, Substitute.For<ITokenProtector>(),
            _email, Substitute.For<IBankNotificationPublisher>(), _clock, Substitute.For<IUnitOfWork>(), _suggester,
            Substitute.For<IManagedCapitalBalanceAligner>(), Substitute.For<IBankHistoryCapitalImporter>(), Substitute.For<IMonobankWebhookRegistrar>()).Sync;
    }

    [Fact]
    public async Task Email_ShowsTimeInTheUserZoneAccountBalanceNoteAndALinkToTheApp()
    {
        // Arrange
        var transaction = new BankTransaction("mono:1", BankTransactionDirection.Incoming, 1234.5m, "UAH", "Vasylyshyn Maksym", "Salary part", Now.AddHours(-2), null, 9999.99m);

        // Act
        await _service.ImportLiveAsync(_connection, [transaction], CancellationToken.None);

        // Assert
        _body.Should().NotBeNull();
        _body.Should().Contain("+1,234.50 UAH");
        _body.Should().Contain("26 Nov 12:00");
        _body.Should().Contain("Mono black");
        _body.Should().Contain("balance 9,999.99 UAH");
        _body.Should().Contain("Vasylyshyn Maksym");
        _body.Should().Contain("Salary part");
        _body.Should().Contain("href=\"https://deed.example/bank\"");
    }

    [Fact]
    public async Task Email_AutoImportedRow_SaysItWasAddedAutomatically()
    {
        // Arrange
        _connection.CapitalId = 5;
        _connection.AutoImport = true;
        var transaction = new BankTransaction("mono:2", BankTransactionDirection.Outgoing, 150m, "UAH", "Silpo", null, Now.AddHours(-1));

        // Act
        await _service.ImportLiveAsync(_connection, [transaction], CancellationToken.None);

        // Assert
        _body.Should().Contain("-150.00 UAH");
        _body.Should().Contain("Added to your capital automatically");
    }

    [Fact]
    public async Task Email_PendingRowWithASuggestion_NamesTheSuggestedCategory()
    {
        // Arrange
        _connection.CapitalId = 5;
        _connection.AutoImport = false;
        _suggester.SuggestAsync(Arg.Any<BankNotification>(), Arg.Any<CancellationToken>()).Returns(new BankCategorySuggestion(3, "Groceries"));
        var transaction = new BankTransaction("mono:3", BankTransactionDirection.Outgoing, 80m, "UAH", "Silpo", null, Now.AddHours(-1), 5411);

        // Act
        await _service.ImportLiveAsync(_connection, [transaction], CancellationToken.None);

        // Assert
        _body.Should().Contain("Waiting for you, suggested category: Groceries");
    }

    [Fact]
    public async Task Email_EncodesTextComingFromTheBank()
    {
        // Arrange
        var transaction = new BankTransaction("mono:4", BankTransactionDirection.Incoming, 1m, "UAH", "<script>alert(1)</script>", "a & b", Now.AddHours(-1));

        // Act
        await _service.ImportLiveAsync(_connection, [transaction], CancellationToken.None);

        // Assert
        _body.Should().NotContain("<script>");
        _body.Should().Contain("&lt;script&gt;");
        _body.Should().Contain("a &amp; b");
    }

    [Fact]
    public async Task Email_AlertsSwitchedOff_SendsNothing()
    {
        // Arrange
        _userSettings.BankAlertsEmailEnabled = false;
        var transaction = new BankTransaction("mono:5", BankTransactionDirection.Incoming, 1m, "UAH", "John", null, Now.AddHours(-1));

        // Act
        await _service.ImportLiveAsync(_connection, [transaction], CancellationToken.None);

        // Assert
        await _email.DidNotReceive().SendAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }
}
