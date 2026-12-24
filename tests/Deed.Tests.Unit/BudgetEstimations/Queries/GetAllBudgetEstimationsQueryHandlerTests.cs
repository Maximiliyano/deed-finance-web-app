using Deed.Application.Auth;
using Deed.Application.BudgetEstimations.Queries.GetAll;
using Deed.Application.Exchanges;
using Deed.Application.Exchanges.Responses;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.BudgetEstimations.Queries;

public sealed class GetAllBudgetEstimationsQueryHandlerTests
{
    private readonly IBudgetEstimationRepository _repositoryMock = Substitute.For<IBudgetEstimationRepository>();
    private readonly ICapitalRepository _capitalRepositoryMock = Substitute.For<ICapitalRepository>();
    private readonly IUserSettingsRepository _settingsMock = Substitute.For<IUserSettingsRepository>();
    private readonly IExchangeRateProvider _ratesMock = Substitute.For<IExchangeRateProvider>();
    private readonly IUser _userMock = Substitute.For<IUser>();

    private readonly GetAllBudgetEstimationsQueryHandler _handler;

    public GetAllBudgetEstimationsQueryHandlerTests()
    {
        _userMock.Id.Returns("user");
        _settingsMock.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new Deed.Domain.Entities.UserSettings { Currency = CurrencyType.USD });
        _ratesMock.GetLatestAsync(Arg.Any<CancellationToken>()).Returns(
            new List<ExchangeResponse> { new("USD", "UAH", 40m, 42m, null) });

        _handler = new GetAllBudgetEstimationsQueryHandler(
            _repositoryMock,
            _capitalRepositoryMock,
            _settingsMock,
            _ratesMock,
            _userMock);
    }

    [Fact]
    public async Task Handle_FillsConvertedAmountCapitalLeftAndPercentOfTotalCapital()
    {
        // Arrange
        var uah = new Capital(1) { Name = "Cash", Balance = 10000m, Currency = CurrencyType.UAH, IncludeInTotal = true };
        var usd = new Capital(2) { Name = "Card", Balance = 100m, Currency = CurrencyType.USD, IncludeInTotal = true };
        var hidden = new Capital(3) { Name = "Hidden", Balance = 5000m, Currency = CurrencyType.UAH, IncludeInTotal = false };
        _capitalRepositoryMock.GetAllAsync(default!, default).ReturnsForAnyArgs(new[] { uah, usd, hidden });
        _repositoryMock.GetAllAsync(default!, default).ReturnsForAnyArgs(new[]
        {
            Estimation(1, 4200m, CurrencyType.UAH, uah),
            Estimation(2, 100m, CurrencyType.USD, uah),
            Estimation(3, 50m, CurrencyType.USD, null)
        });

        // Act
        var result = await _handler.Handle(new GetAllBudgetEstimationsQuery(DateTime.UtcNow, DateTime.UtcNow), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var items = result.Value.ToList();
        items[0].BudgetAmountInUserCurrency.Should().Be(105m);
        items[0].CapitalCurrency.Should().Be("UAH");
        items[0].CapitalLeft.Should().Be(5800m);
        items[0].PercentOfCapital.Should().Be(30);
        items[1].BudgetAmountInUserCurrency.Should().Be(100m);
        items[1].CapitalLeft.Should().Be(5800m);
        items[1].PercentOfCapital.Should().Be(29);
        items[2].BudgetAmountInUserCurrency.Should().Be(50m);
        items[2].CapitalCurrency.Should().BeNull();
        items[2].CapitalLeft.Should().BeNull();
        items[2].PercentOfCapital.Should().Be(14);
    }

    [Fact]
    public async Task Handle_CapsThePercentAtOneHundred()
    {
        // Arrange
        var usd = new Capital(1) { Name = "Card", Balance = 100m, Currency = CurrencyType.USD, IncludeInTotal = true };
        _capitalRepositoryMock.GetAllAsync(default!, default).ReturnsForAnyArgs(new[] { usd });
        _repositoryMock.GetAllAsync(default!, default).ReturnsForAnyArgs(new[] { Estimation(1, 1000m, CurrencyType.USD, usd) });

        // Act
        var result = await _handler.Handle(new GetAllBudgetEstimationsQuery(DateTime.UtcNow, DateTime.UtcNow), CancellationToken.None);

        // Assert
        result.Value.Single().PercentOfCapital.Should().Be(100);
        result.Value.Single().CapitalLeft.Should().Be(-900m);
    }

    [Fact]
    public async Task Handle_WithoutCountedCapital_ReturnsZeroPercent()
    {
        // Arrange
        var hidden = new Capital(1) { Name = "Hidden", Balance = 100m, Currency = CurrencyType.USD, IncludeInTotal = false };
        _capitalRepositoryMock.GetAllAsync(default!, default).ReturnsForAnyArgs(new[] { hidden });
        _repositoryMock.GetAllAsync(default!, default).ReturnsForAnyArgs(new[] { Estimation(1, 10m, CurrencyType.USD, hidden) });

        // Act
        var result = await _handler.Handle(new GetAllBudgetEstimationsQuery(DateTime.UtcNow, DateTime.UtcNow), CancellationToken.None);

        // Assert
        result.Value.Single().PercentOfCapital.Should().Be(0);
    }

    [Fact]
    public async Task Handle_WithoutSavedSettings_ConvertsToTheDefaultCurrency()
    {
        // Arrange
        _settingsMock.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((Deed.Domain.Entities.UserSettings?)null);
        _capitalRepositoryMock.GetAllAsync(default!, default).ReturnsForAnyArgs(Array.Empty<Capital>());
        _repositoryMock.GetAllAsync(default!, default).ReturnsForAnyArgs(new[] { Estimation(1, 100m, CurrencyType.USD, null) });

        // Act
        var result = await _handler.Handle(new GetAllBudgetEstimationsQuery(DateTime.UtcNow, DateTime.UtcNow), CancellationToken.None);

        // Assert
        result.Value.Single().BudgetAmountInUserCurrency.Should().Be(4200m);
    }

    private static BudgetEstimation Estimation(
        int id,
        decimal amount,
        CurrencyType currency,
        Capital? capital) =>
        new(id)
        {
            Description = $"E{id}",
            BudgetAmount = amount,
            BudgetCurrency = currency,
            CapitalId = capital?.Id,
            Capital = capital
        };
}
