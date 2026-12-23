using Deed.Application.Auth;
using Deed.Application.Exchanges;
using Deed.Application.Exchanges.Responses;
using Deed.Application.Goals.Queries.GetAll;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.Goals.Queries;

public sealed class GetAllGoalsQueryHandlerTests
{
    private readonly IGoalRepository _repositoryMock = Substitute.For<IGoalRepository>();
    private readonly IUserSettingsRepository _settingsMock = Substitute.For<IUserSettingsRepository>();
    private readonly IExchangeRateProvider _ratesMock = Substitute.For<IExchangeRateProvider>();
    private readonly IUser _userMock = Substitute.For<IUser>();

    private readonly GetAllGoalsQueryHandler _handler;

    public GetAllGoalsQueryHandlerTests()
    {
        _userMock.Id.Returns("user");
        _ratesMock.GetLatestAsync(Arg.Any<CancellationToken>()).Returns(
            new List<ExchangeResponse> { new("USD", "UAH", 40m, 42m, null) });

        _handler = new GetAllGoalsQueryHandler(_repositoryMock, _settingsMock, _ratesMock, _userMock);
    }

    [Fact]
    public async Task Handle_ReturnsTheRemainingAmountInTheUserCurrency()
    {
        // Arrange
        _settingsMock.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new Deed.Domain.Entities.UserSettings { Currency = CurrencyType.UAH });
        _repositoryMock.GetAllAsync(default!, default).ReturnsForAnyArgs(new[]
        {
            NewGoal(1, 1000m, 100m, CurrencyType.USD),
            NewGoal(2, 500m, 800m, CurrencyType.UAH),
            NewGoal(3, 200m, 0m, CurrencyType.UAH)
        });

        // Act
        var result = await _handler.Handle(new GetAllGoalsQuery(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var items = result.Value.ToList();
        items[0].RemainingInUserCurrency.Should().Be(37800m);
        items[1].RemainingInUserCurrency.Should().Be(-300m);
        items[2].RemainingInUserCurrency.Should().Be(200m);
    }

    [Fact]
    public async Task Handle_WithoutSavedSettings_UsesTheDefaultCurrency()
    {
        // Arrange
        _settingsMock.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((Deed.Domain.Entities.UserSettings?)null);
        _repositoryMock.GetAllAsync(default!, default).ReturnsForAnyArgs(new[] { NewGoal(1, 100m, 0m, CurrencyType.USD) });

        // Act
        var result = await _handler.Handle(new GetAllGoalsQuery(), CancellationToken.None);

        // Assert
        result.Value.Single().RemainingInUserCurrency.Should().Be(4200m);
    }

    [Fact]
    public async Task Handle_WhenTheUserCurrencyIsUsd_ConvertsWithTheBuyRate()
    {
        // Arrange
        _settingsMock.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new Deed.Domain.Entities.UserSettings { Currency = CurrencyType.USD });
        _repositoryMock.GetAllAsync(default!, default).ReturnsForAnyArgs(new[] { NewGoal(1, 4000m, 0m, CurrencyType.UAH) });

        // Act
        var result = await _handler.Handle(new GetAllGoalsQuery(), CancellationToken.None);

        // Assert
        result.Value.Single().RemainingInUserCurrency.Should().Be(100m);
    }

    private static Goal NewGoal(
        int id,
        decimal target,
        decimal current,
        CurrencyType currency) =>
        new(id)
        {
            Title = $"G{id}",
            TargetAmount = target,
            CurrentAmount = current,
            Currency = currency
        };
}
