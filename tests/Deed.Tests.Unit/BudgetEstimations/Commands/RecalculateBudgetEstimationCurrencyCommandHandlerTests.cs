using Deed.Application.Auth;
using Deed.Application.BudgetEstimations.Commands.RecalculateCurrency;
using Deed.Application.Exchanges;
using Deed.Application.Exchanges.Responses;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.BudgetEstimations.Commands;

public sealed class RecalculateBudgetEstimationCurrencyCommandHandlerTests
{
    private readonly IBudgetEstimationRepository _repositoryMock = Substitute.For<IBudgetEstimationRepository>();
    private readonly ICapitalRepository _capitalRepositoryMock = Substitute.For<ICapitalRepository>();
    private readonly IExchangeRateProvider _ratesMock = Substitute.For<IExchangeRateProvider>();
    private readonly IUnitOfWork _unitOfWorkMock = Substitute.For<IUnitOfWork>();
    private readonly IUser _userMock = Substitute.For<IUser>();

    private readonly RecalculateBudgetEstimationCurrencyCommandHandler _handler;

    public RecalculateBudgetEstimationCurrencyCommandHandlerTests()
    {
        _userMock.Id.Returns("user");
        _ratesMock.GetLatestAsync(Arg.Any<CancellationToken>()).Returns(
            new List<ExchangeResponse> { new("USD", "UAH", 40m, 42m, null) });

        _handler = new RecalculateBudgetEstimationCurrencyCommandHandler(
            _repositoryMock,
            _capitalRepositoryMock,
            _ratesMock,
            _unitOfWorkMock,
            _userMock);
    }

    [Fact]
    public async Task Handle_ConvertsEveryForeignEstimationAndSavesOnce()
    {
        // Arrange
        var capital = new Capital(1) { Name = "Main", Balance = 0m, Currency = CurrencyType.UAH };
        var first = new BudgetEstimation { Description = "A", BudgetAmount = 100m, BudgetCurrency = CurrencyType.USD };
        var second = new BudgetEstimation { Description = "B", BudgetAmount = 0.01m, BudgetCurrency = CurrencyType.USD };
        _capitalRepositoryMock.GetAsync(default!, default).ReturnsForAnyArgs(capital);
        _repositoryMock.GetAllAsync(default!, default).ReturnsForAnyArgs(new[] { first, second });

        // Act
        var result = await _handler.Handle(new RecalculateBudgetEstimationCurrencyCommand(1), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(2);
        first.BudgetAmount.Should().Be(4200m);
        first.BudgetCurrency.Should().Be(CurrencyType.UAH);
        second.BudgetAmount.Should().Be(0.42m);
        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenNothingNeedsConverting_DoesNotLoadRatesOrSave()
    {
        // Arrange
        var capital = new Capital(1) { Name = "Main", Balance = 0m, Currency = CurrencyType.UAH };
        _capitalRepositoryMock.GetAsync(default!, default).ReturnsForAnyArgs(capital);
        _repositoryMock.GetAllAsync(default!, default).ReturnsForAnyArgs(Array.Empty<BudgetEstimation>());

        // Act
        var result = await _handler.Handle(new RecalculateBudgetEstimationCurrencyCommand(1), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(0);
        await _ratesMock.DidNotReceive().GetLatestAsync(Arg.Any<CancellationToken>());
        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenCapitalIsNotFound_ReturnsNotFound()
    {
        // Arrange
        _capitalRepositoryMock.GetAsync(default!, default).ReturnsForAnyArgs((Capital?)null);

        // Act
        var result = await _handler.Handle(new RecalculateBudgetEstimationCurrencyCommand(1), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().Contain(DomainErrors.General.NotFound("capital"));
        await _repositoryMock.DidNotReceiveWithAnyArgs().GetAllAsync(default!, default);
        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenOneRateIsMissing_FailsAndLeavesEveryEstimationUntouched()
    {
        // Arrange
        var capital = new Capital(1) { Name = "Main", Balance = 0m, Currency = CurrencyType.UAH };
        var convertible = new BudgetEstimation { Description = "A", BudgetAmount = 100m, BudgetCurrency = CurrencyType.USD };
        var missing = new BudgetEstimation { Description = "B", BudgetAmount = 50m, BudgetCurrency = CurrencyType.EUR };
        _capitalRepositoryMock.GetAsync(default!, default).ReturnsForAnyArgs(capital);
        _repositoryMock.GetAllAsync(default!, default).ReturnsForAnyArgs(new[] { convertible, missing });

        // Act
        var result = await _handler.Handle(new RecalculateBudgetEstimationCurrencyCommand(1), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().Contain(DomainErrors.Exchange.RateNotFound);
        convertible.BudgetAmount.Should().Be(100m);
        convertible.BudgetCurrency.Should().Be(CurrencyType.USD);
        missing.BudgetCurrency.Should().Be(CurrencyType.EUR);
        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
