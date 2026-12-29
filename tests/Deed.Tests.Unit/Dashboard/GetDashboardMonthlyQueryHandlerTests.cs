using Deed.Application.Auth;
using Deed.Application.Dashboard.Queries.GetMonthly;
using Deed.Application.Exchanges;
using Deed.Application.Exchanges.Responses;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.Dashboard;

public sealed class GetDashboardMonthlyQueryHandlerTests
{
    private static readonly DateTime YearStart = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime YearEnd = new(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly IUser _user = Substitute.For<IUser>();
    private readonly IExpenseRepository _expenseRepository = Substitute.For<IExpenseRepository>();
    private readonly IIncomeRepository _incomeRepository = Substitute.For<IIncomeRepository>();
    private readonly IUserSettingsRepository _userSettingsRepository = Substitute.For<IUserSettingsRepository>();
    private readonly IExchangeRateProvider _exchangeRateProvider = Substitute.For<IExchangeRateProvider>();

    private readonly GetDashboardMonthlyQueryHandler _handler;

    public GetDashboardMonthlyQueryHandlerTests()
    {
        _user.Id.Returns("testuser");
        _exchangeRateProvider.GetLatestAsync(Arg.Any<CancellationToken>())
            .Returns([new ExchangeResponse("USD", "UAH", 40m, 40m, null)]);

        _expenseRepository.GetCategoryPointsAsync(Arg.Any<string>(), Arg.Any<IReadOnlyCollection<int>?>(), Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(
            [
                new CategoryPoint(2, "Food", CurrencyType.UAH, new DateTimeOffset(2026, 1, 10, 10, 0, 0, TimeSpan.Zero), 300m),
                new CategoryPoint(2, "Food", CurrencyType.UAH, new DateTimeOffset(2026, 1, 20, 10, 0, 0, TimeSpan.Zero), 100m),
                new CategoryPoint(3, "Rent", CurrencyType.USD, new DateTimeOffset(2026, 3, 5, 10, 0, 0, TimeSpan.Zero), 10m)
            ]);
        _incomeRepository.GetCategoryPointsAsync(Arg.Any<string>(), Arg.Any<IReadOnlyCollection<int>?>(), Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns([new CategoryPoint(1, "Salary", CurrencyType.UAH, new DateTimeOffset(2026, 1, 31, 23, 30, 0, TimeSpan.Zero), 1000m)]);

        _handler = new GetDashboardMonthlyQueryHandler(
            _user, _expenseRepository, _incomeRepository, _userSettingsRepository, _exchangeRateProvider);
    }

    [Fact]
    public async Task Handle_ReturnsEveryMonthOfTheYearInOrder()
    {
        // Arrange
        var query = new GetDashboardMonthlyQuery(YearStart, YearEnd, "UAH");

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Currency.Should().Be("UAH");
        result.Value.Months.Select(m => (m.Year, m.Month)).Should().Equal(Enumerable.Range(1, 12).Select(m => (2026, m)));
    }

    [Fact]
    public async Task Handle_SumsEachMonthAndBreaksItDownByCategory()
    {
        // Arrange
        var query = new GetDashboardMonthlyQuery(YearStart, YearEnd, "UAH");

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        var january = result.Value.Months[0];
        january.Expense.Should().Be(400m);
        january.Income.Should().Be(1000m);
        january.ExpensesByCategory.Should().ContainSingle().Which.Should().BeEquivalentTo(new { Name = "Food", Amount = 400m, Percentage = 100m });
        january.IncomesByCategory.Should().ContainSingle().Which.Name.Should().Be("Salary");

        var march = result.Value.Months[2];
        march.Expense.Should().Be(400m);
        march.Income.Should().Be(0m);
        march.ExpensesByCategory.Should().ContainSingle().Which.Name.Should().Be("Rent");

        var february = result.Value.Months[1];
        february.Expense.Should().Be(0m);
        february.Income.Should().Be(0m);
        february.ExpensesByCategory.Should().BeEmpty();
        february.IncomesByCategory.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_KeepsTheRequestedCurrencyWithoutConverting()
    {
        // Arrange
        var query = new GetDashboardMonthlyQuery(YearStart, YearEnd, "USD");

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.Value.Currency.Should().Be("USD");
        result.Value.Months[2].Expense.Should().Be(10m);
    }

    [Fact]
    public async Task Handle_PlacesPointsInTheMonthOfTheUserTimeZone()
    {
        // Arrange
        _userSettingsRepository.GetAsync("testuser", Arg.Any<CancellationToken>())
            .Returns(new Domain.Entities.UserSettings { TimeZoneId = "Europe/Kyiv", Currency = CurrencyType.UAH });
        var query = new GetDashboardMonthlyQuery(YearStart, YearEnd);

        // Act
        var result = await _handler.Handle(query, CancellationToken.None);

        // Assert
        result.Value.Months[0].Income.Should().Be(0m);
        result.Value.Months[1].Income.Should().Be(1000m);
    }

    [Fact]
    public async Task Handle_PassesAnEmptyCapitalFilterAsNull()
    {
        // Arrange
        var query = new GetDashboardMonthlyQuery(YearStart, YearEnd, "UAH", []);

        // Act
        await _handler.Handle(query, CancellationToken.None);

        // Assert
        await _expenseRepository.Received(1).GetCategoryPointsAsync("testuser", null, Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
        await _incomeRepository.Received(1).GetCategoryPointsAsync("testuser", null, Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ForwardsTheSelectedCapitals()
    {
        // Arrange
        var query = new GetDashboardMonthlyQuery(YearStart, YearEnd, "UAH", [4, 7]);

        // Act
        await _handler.Handle(query, CancellationToken.None);

        // Assert
        await _expenseRepository.Received(1).GetCategoryPointsAsync("testuser", Arg.Is<IReadOnlyCollection<int>?>(ids => ids != null && ids.SequenceEqual(new[] { 4, 7 })), new DateTimeOffset(YearStart), new DateTimeOffset(YearEnd), Arg.Any<CancellationToken>());
    }
}
