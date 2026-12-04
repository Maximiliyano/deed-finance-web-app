using Deed.Application.Auth;
using Deed.Application.Goals.Commands.Update;
using Deed.Application.Goals.Planning;
using Deed.Application.Goals.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.Goals.Commands;

public sealed class UpdateGoalCommandHandlerTests
{
    private readonly IGoalRepository _repositoryMock = Substitute.For<IGoalRepository>();
    private readonly IGoalEstimationRecalculator _recalculatorMock = Substitute.For<IGoalEstimationRecalculator>();
    private readonly IUnitOfWork _unitOfWorkMock = Substitute.For<IUnitOfWork>();
    private readonly IUser _userMock = Substitute.For<IUser>();

    private readonly UpdateGoalCommandHandler _handler;

    public UpdateGoalCommandHandlerTests()
    {
        _userMock.Id.Returns("testuser");
        _handler = new UpdateGoalCommandHandler(_repositoryMock, _recalculatorMock, _unitOfWorkMock, _userMock);
    }

    [Fact]
    public async Task Handle_WhenGoalExists_ReturnsSuccess()
    {
        // Arrange
        var goal = new Goal(1)
        {
            Title = "Old",
            TargetAmount = 1000m,
            Currency = CurrencyType.USD
        };
        var command = new UpdateGoalCommand(
            1, "New Title", 5000m, nameof(CurrencyType.EUR),
            1000m, null, "note", true);

        _repositoryMock.GetAsync(Arg.Any<GoalByIdSpecification>()).Returns(goal);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();

        goal.Title.Should().Be("New Title");
        goal.TargetAmount.Should().Be(5000m);
        goal.IsCompleted.Should().BeTrue();

        _repositoryMock.Received(1).Update(goal);
        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenDeadlineChanges_RecalculatesTheGoalEstimationsBeforeSaving()
    {
        // Arrange
        var goal = new Goal(1)
        {
            Title = "Car",
            TargetAmount = 1000m,
            Currency = CurrencyType.USD,
            Deadline = new DateTimeOffset(2027, 1, 20, 0, 0, 0, TimeSpan.Zero)
        };
        var newDeadline = new DateTimeOffset(2027, 3, 20, 0, 0, 0, TimeSpan.Zero);
        var command = new UpdateGoalCommand(1, "Car", 1000m, nameof(CurrencyType.USD), 0m, newDeadline, null, false);

        _repositoryMock.GetAsync(Arg.Any<GoalByIdSpecification>()).Returns(goal);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        goal.Deadline.Should().Be(newDeadline);

        Received.InOrder(() =>
        {
            _recalculatorMock.RecalculateAsync(goal, "testuser", Arg.Any<CancellationToken>());
            _unitOfWorkMock.SaveChangesAsync(Arg.Any<CancellationToken>());
        });
    }

    [Theory]
    [InlineData(2000, "USD", 0)]
    [InlineData(1000, "EUR", 0)]
    [InlineData(1000, "USD", 250)]
    public async Task Handle_WhenTargetCurrencyOrBalanceChanges_RecalculatesTheGoalEstimations(
        decimal target,
        string currency,
        decimal current)
    {
        // Arrange
        var goal = new Goal(1) { Title = "Car", TargetAmount = 1000m, Currency = CurrencyType.USD };
        var command = new UpdateGoalCommand(1, "Car", target, currency, current, null, null, false);

        _repositoryMock.GetAsync(Arg.Any<GoalByIdSpecification>()).Returns(goal);

        // Act
        await _handler.Handle(command, CancellationToken.None);

        // Assert
        await _recalculatorMock.Received(1).RecalculateAsync(goal, "testuser", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenOnlyTheTitleChanges_DoesNotRecalculate()
    {
        // Arrange
        var goal = new Goal(1) { Title = "Car", TargetAmount = 1000m, Currency = CurrencyType.USD };
        var command = new UpdateGoalCommand(1, "New car", 1000m, nameof(CurrencyType.USD), 0m, null, null, false);

        _repositoryMock.GetAsync(Arg.Any<GoalByIdSpecification>()).Returns(goal);

        // Act
        await _handler.Handle(command, CancellationToken.None);

        // Assert
        await _recalculatorMock.DidNotReceive().RecalculateAsync(Arg.Any<Goal>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenNothingChanges_DoesNotRecalculateOrSave()
    {
        // Arrange
        var goal = new Goal(1) { Title = "Car", TargetAmount = 1000m, Currency = CurrencyType.USD };
        var command = new UpdateGoalCommand(1, "Car", 1000m, nameof(CurrencyType.USD), 0m, null, null, false);

        _repositoryMock.GetAsync(Arg.Any<GoalByIdSpecification>()).Returns(goal);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await _recalculatorMock.DidNotReceive().RecalculateAsync(Arg.Any<Goal>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenGoalNotFound_ReturnsFailure()
    {
        // Arrange
        var command = new UpdateGoalCommand(
            99, "Title", 100m, nameof(CurrencyType.UAH),
            0m, null, null, false);

        _repositoryMock.GetAsync(Arg.Any<GoalByIdSpecification>()).Returns((Goal?)null);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().OnlyContain(e => e == DomainErrors.General.NotFound("goal"));

        _repositoryMock.DidNotReceive().Update(Arg.Any<Goal>());
        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
