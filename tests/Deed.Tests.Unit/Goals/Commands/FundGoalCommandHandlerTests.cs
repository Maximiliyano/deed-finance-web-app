using Deed.Application.Auth;
using Deed.Application.Goals.Commands.Fund;
using Deed.Application.Goals.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.Goals.Commands;

public sealed class FundGoalCommandHandlerTests
{
    private readonly IGoalRepository _goalRepositoryMock = Substitute.For<IGoalRepository>();
    private readonly ICapitalRepository _capitalRepositoryMock = Substitute.For<ICapitalRepository>();
    private readonly IUnitOfWork _unitOfWorkMock = Substitute.For<IUnitOfWork>();
    private readonly IUser _userMock = Substitute.For<IUser>();

    private readonly FundGoalCommandHandler _handler;

    public FundGoalCommandHandlerTests()
    {
        _userMock.Id.Returns("testuser");
        _handler = new FundGoalCommandHandler(_goalRepositoryMock, _capitalRepositoryMock, _unitOfWorkMock, _userMock);
    }

    [Fact]
    public async Task Handle_WhenGoalAndCapitalExist_MovesMoneyFromCapitalToGoal()
    {
        // Arrange
        var goal = new Goal(1) { Title = "Car", TargetAmount = 10_000m, Currency = CurrencyType.USD, CurrentAmount = 1_000m };
        var capital = new Capital(2) { Name = "Cash", Balance = 50_000m, Currency = CurrencyType.UAH };
        _goalRepositoryMock.GetAsync(Arg.Any<GoalByIdSpecification>()).Returns(goal);
        _capitalRepositoryMock.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(capital);

        // Act
        var result = await _handler.Handle(new FundGoalCommand(1, 2, 4_000m, 100m), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        capital.Balance.Should().Be(46_000m);
        goal.CurrentAmount.Should().Be(1_100m);
        _goalRepositoryMock.Received(1).Update(goal);
        _capitalRepositoryMock.Received(1).Update(capital);
        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenCapitalIsOnlyForSavings_ReturnsFailureAndChangesNothing()
    {
        // Arrange
        var goal = new Goal(1) { Title = "Car", TargetAmount = 10_000m, Currency = CurrencyType.USD, CurrentAmount = 1_000m };
        var capital = new Capital(2) { Name = "Vault", Balance = 50_000m, Currency = CurrencyType.UAH, OnlyForSavings = true };
        _goalRepositoryMock.GetAsync(Arg.Any<GoalByIdSpecification>()).Returns(goal);
        _capitalRepositoryMock.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(capital);

        // Act
        var result = await _handler.Handle(new FundGoalCommand(1, 2, 4_000m, 100m), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().Contain(DomainErrors.Capital.ForSavingsOnly);
        capital.Balance.Should().Be(50_000m);
        goal.CurrentAmount.Should().Be(1_000m);
        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenGoalNotFound_ReturnsFailure()
    {
        // Arrange
        _goalRepositoryMock.GetAsync(Arg.Any<GoalByIdSpecification>()).Returns((Goal?)null);

        // Act
        var result = await _handler.Handle(new FundGoalCommand(99, 2, 10m, 10m), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().OnlyContain(e => e == DomainErrors.General.NotFound("goal"));
        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenCapitalNotFound_ReturnsFailureAndKeepsGoalUntouched()
    {
        // Arrange
        var goal = new Goal(1) { Title = "Car", TargetAmount = 10_000m, Currency = CurrencyType.USD, CurrentAmount = 1_000m };
        _goalRepositoryMock.GetAsync(Arg.Any<GoalByIdSpecification>()).Returns(goal);
        _capitalRepositoryMock.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns((Capital?)null);

        // Act
        var result = await _handler.Handle(new FundGoalCommand(1, 99, 10m, 10m), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().OnlyContain(e => e == DomainErrors.General.NotFound("capital"));
        goal.CurrentAmount.Should().Be(1_000m);
        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
