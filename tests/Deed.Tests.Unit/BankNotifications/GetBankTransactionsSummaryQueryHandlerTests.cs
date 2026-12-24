using Deed.Application.Auth;
using Deed.Application.BankConnections.Specifications;
using Deed.Application.BankNotifications.Queries.GetSummary;
using Deed.Application.BankNotifications.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.BankNotifications;

public sealed class GetBankTransactionsSummaryQueryHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);

    private readonly IUser _userMock = Substitute.For<IUser>();
    private readonly IBankNotificationRepository _repositoryMock = Substitute.For<IBankNotificationRepository>();
    private readonly IBankConnectionRepository _connectionsMock = Substitute.For<IBankConnectionRepository>();
    private readonly IUserSettingsRepository _settingsMock = Substitute.For<IUserSettingsRepository>();
    private readonly IDateTimeProvider _clockMock = Substitute.For<IDateTimeProvider>();

    private readonly GetBankTransactionsSummaryQueryHandler _handler;

    public GetBankTransactionsSummaryQueryHandlerTests()
    {
        _userMock.Id.Returns("owner");
        _clockMock.UtcNow.Returns(Now);
        _connectionsMock
            .GetAllAsync(Arg.Any<BankConnectionByUserSpecification>(), Arg.Any<CancellationToken>())
            .Returns([new BankConnection(1) { EncryptedToken = "x", AccountIban = "UA1", Label = "Main" }]);
        _repositoryMock
            .GetCounterpartyTotalsAsync(Arg.Any<BankTransactionsSummarySpecification>(), Arg.Any<CancellationToken>())
            .Returns([]);

        _handler = new GetBankTransactionsSummaryQueryHandler(_userMock, _repositoryMock, _connectionsMock, _settingsMock, _clockMock);
    }

    [Fact]
    public async Task Handle_MonthPeriod_GroupsPerCurrencyAndMonth()
    {
        // Arrange
        ReturnPoints(
            Point(1, "UAH", BankTransactionDirection.Incoming, BankTransactionType.TopUp, 2026, 11, 3, 1000m),
            Point(1, "UAH", BankTransactionDirection.Outgoing, BankTransactionType.Payment, 2026, 11, 20, 100m),
            Point(1, "UAH", BankTransactionDirection.Outgoing, BankTransactionType.Payment, 2026, 11, 21, 50m),
            Point(1, "UAH", BankTransactionDirection.Outgoing, BankTransactionType.Payment, 2026, 11, 22, 50m),
            Point(1, "UAH", BankTransactionDirection.Outgoing, BankTransactionType.Payment, 2026, 11, 23, 50m),
            Point(1, "UAH", BankTransactionDirection.Outgoing, BankTransactionType.Exchange, 2026, 10, 5, 100m),
            Point(1, "USD", BankTransactionDirection.Incoming, BankTransactionType.Exchange, 2026, 10, 5, 2m));

        // Act
        var result = await _handler.Handle(new GetBankTransactionsSummaryQuery("month"), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Period.Should().Be("Month");
        result.Value.From.Should().Be(new DateTimeOffset(2025, 12, 1, 0, 0, 0, TimeSpan.Zero));
        result.Value.Currencies.Select(c => c.Currency).Should().Equal("UAH", "USD");

        var uah = result.Value.Currencies[0];
        uah.Income.Should().Be(1000m);
        uah.Expense.Should().Be(250m);
        uah.ExchangeOut.Should().Be(100m);
        uah.ExchangeIn.Should().Be(0m);
        uah.Count.Should().Be(6);
        result.Value.Currencies[1].Income.Should().Be(0m);
        result.Value.Currencies[1].ExchangeIn.Should().Be(2m);
        uah.Periods.Select(p => p.Start).Should().Equal(new DateOnly(2026, 11, 1), new DateOnly(2026, 10, 1));
        uah.Periods[0].Income.Should().Be(1000m);
        uah.Periods[0].Expense.Should().Be(250m);
        uah.Types.Select(t => t.Type).Should().Equal("TopUp", "Payment", "Exchange");
    }

    [Theory]
    [InlineData("day", 2026, 11, 20)]
    [InlineData("year", 2026, 1, 1)]
    public async Task Handle_Period_BucketsByDayOrYear(
        string period,
        int year,
        int month,
        int day)
    {
        // Arrange
        ReturnPoints(Point(1, "UAH", BankTransactionDirection.Outgoing, BankTransactionType.Payment, 2026, 11, 20, 50m));

        // Act
        var result = await _handler.Handle(new GetBankTransactionsSummaryQuery(period), CancellationToken.None);

        // Assert
        result.Value.Currencies.Single().Periods.Single().Start.Should().Be(new DateOnly(year, month, day));
    }

    [Fact]
    public async Task Handle_TransactionsOfSeveralAccounts_SplitsPerAccount()
    {
        // Arrange
        ReturnPoints(
            Point(1, "UAH", BankTransactionDirection.Incoming, BankTransactionType.TopUp, 2026, 11, 3, 100m),
            Point(null, "UAH", BankTransactionDirection.Outgoing, BankTransactionType.Payment, 2026, 11, 4, 10m),
            Point(null, "UAH", BankTransactionDirection.Outgoing, BankTransactionType.Payment, 2026, 11, 4, 20m));

        // Act
        var result = await _handler.Handle(new GetBankTransactionsSummaryQuery(), CancellationToken.None);

        // Assert
        var accounts = result.Value.Currencies.Single().Accounts;
        accounts.Select(a => a.Label).Should().Equal("Main", "Other");
        accounts[0].ConnectionId.Should().Be(1);
        accounts[0].Income.Should().Be(100m);
        accounts[1].ConnectionId.Should().BeNull();
        accounts[1].Expense.Should().Be(30m);
    }

    [Fact]
    public async Task Handle_Counterparties_ReturnsTopFiveMergedByNameAndDirection()
    {
        // Arrange
        ReturnPoints(Point(1, "UAH", BankTransactionDirection.Outgoing, BankTransactionType.Payment, 2026, 11, 4, 600m));
        var rows = Enumerable.Range(1, 6)
            .Select(i => new BankCounterpartyTotal("UAH", BankTransactionDirection.Outgoing, $"Shop {i}", i * 10m, 1))
            .Append(new BankCounterpartyTotal("UAH", BankTransactionDirection.Outgoing, "shop 6", 5m, 1))
            .Append(new BankCounterpartyTotal("UAH", BankTransactionDirection.Outgoing, null, 1m, 1))
            .Append(new BankCounterpartyTotal("UAH", BankTransactionDirection.Incoming, "Employer", 900m, 1))
            .Append(new BankCounterpartyTotal("USD", BankTransactionDirection.Outgoing, "Other currency", 999m, 1))
            .ToList();
        _repositoryMock
            .GetCounterpartyTotalsAsync(Arg.Any<BankTransactionsSummarySpecification>(), Arg.Any<CancellationToken>())
            .Returns(rows);

        // Act
        var result = await _handler.Handle(new GetBankTransactionsSummaryQuery(), CancellationToken.None);

        // Assert
        var uah = result.Value.Currencies.Single();
        uah.TopExpense.Should().HaveCount(5);
        uah.TopExpense[0].Name.Should().Be("Shop 6");
        uah.TopExpense[0].Amount.Should().Be(65m);
        uah.TopExpense.Select(c => c.Name).Should().NotContain("Other currency");
        uah.TopIncome.Single().Name.Should().Be("Employer");
    }

    [Fact]
    public async Task Handle_UserTimeZone_BucketsLateEveningInLocalDay()
    {
        // Arrange
        _settingsMock.GetAsync("owner", Arg.Any<CancellationToken>()).Returns(new Domain.Entities.UserSettings { TimeZoneId = "Europe/Kyiv" });
        ReturnPoints(Point(1, "UAH", BankTransactionDirection.Outgoing, BankTransactionType.Payment, 2026, 11, 19, 50m, hour: 22));

        // Act
        var result = await _handler.Handle(new GetBankTransactionsSummaryQuery("day"), CancellationToken.None);

        // Assert
        result.Value.Currencies.Single().Periods.Single().Start.Should().Be(new DateOnly(2026, 11, 20));
    }

    [Fact]
    public async Task Handle_MonthPeriod_MovesLateEveningOfTheLastDayToTheNextLocalMonth()
    {
        // Arrange
        _settingsMock.GetAsync("owner", Arg.Any<CancellationToken>()).Returns(new Domain.Entities.UserSettings { TimeZoneId = "Europe/Kyiv" });
        ReturnPoints(
            Point(1, "UAH", BankTransactionDirection.Outgoing, BankTransactionType.Payment, 2026, 11, 30, 10m, hour: 21),
            Point(1, "UAH", BankTransactionDirection.Outgoing, BankTransactionType.Payment, 2026, 11, 30, 25m, hour: 22));

        // Act
        var result = await _handler.Handle(new GetBankTransactionsSummaryQuery("month"), CancellationToken.None);

        // Assert
        var periods = result.Value.Currencies.Single().Periods;
        periods.Select(p => p.Start).Should().Equal(new DateOnly(2026, 12, 1), new DateOnly(2026, 11, 1));
        periods[0].Expense.Should().Be(25m);
        periods[1].Expense.Should().Be(10m);
    }

    [Fact]
    public async Task Handle_ConnectionFilter_PassesItToRepository()
    {
        // Arrange
        ReturnPoints();

        // Act
        await _handler.Handle(new GetBankTransactionsSummaryQuery(ConnectionId: 1), CancellationToken.None);

        // Assert
        await _repositoryMock.Received(1).GetPointsAsync(Arg.Any<BankTransactionsSummarySpecification>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ProviderFilter_RestrictsToThatProvidersConnections()
    {
        // Arrange
        _connectionsMock
            .GetAllAsync(Arg.Any<BankConnectionByUserSpecification>(), Arg.Any<CancellationToken>())
            .Returns(
            [
                new BankConnection(1) { EncryptedToken = "x", AccountIban = "UA1", Label = "Privat", Provider = BankProvider.PrivatAutoclient },
                new BankConnection(2) { EncryptedToken = "x", AccountIban = "UA2", Label = "Mono", Provider = BankProvider.Monobank }
            ]);
        ISpecification<BankNotification>? captured = null;
        _repositoryMock
            .GetPointsAsync(Arg.Do<ISpecification<BankNotification>>(s => captured = s), Arg.Any<CancellationToken>())
            .Returns([]);

        // Act
        await _handler.Handle(new GetBankTransactionsSummaryQuery(Provider: "monobank"), CancellationToken.None);

        // Assert
        var matches = captured!.Criteria!.Compile();
        matches(Notification(2)).Should().BeTrue();
        matches(Notification(1)).Should().BeFalse();
    }

    [Fact]
    public async Task Handle_NoTransactions_ReturnsEmptyCurrencies()
    {
        // Arrange
        ReturnPoints();

        // Act
        var result = await _handler.Handle(new GetBankTransactionsSummaryQuery(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Currencies.Should().BeEmpty();
    }

    private static BankNotification Notification(int connectionId)
        => new()
        {
            ExternalId = "x",
            Kind = BankNotificationKind.Transaction,
            Direction = BankTransactionDirection.Incoming,
            OccurredAt = Now.AddDays(-1),
            BankConnectionId = connectionId,
            CreatedBy = "owner"
        };

    private void ReturnPoints(params BankTransactionPoint[] points)
        => _repositoryMock
            .GetPointsAsync(Arg.Any<BankTransactionsSummarySpecification>(), Arg.Any<CancellationToken>())
            .Returns(points);

    private static BankTransactionPoint Point(
        int? connectionId,
        string currency,
        BankTransactionDirection direction,
        BankTransactionType type,
        int year,
        int month,
        int day,
        decimal amount,
        int hour = 12)
        => new(connectionId, currency, direction, type, new DateTimeOffset(year, month, day, hour, 0, 0, TimeSpan.Zero), amount);
}
