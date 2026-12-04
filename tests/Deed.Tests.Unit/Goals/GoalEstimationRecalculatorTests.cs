using Deed.Application.BudgetEstimations.Specifications;
using Deed.Application.Goals.Planning;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;
using UserSettingsEntity = Deed.Domain.Entities.UserSettings;

namespace Deed.Tests.Unit.Goals;

public sealed class GoalEstimationRecalculatorTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 3, 9, 0, 0, TimeSpan.Zero);

    private readonly IBudgetEstimationRepository _repository = Substitute.For<IBudgetEstimationRepository>();
    private readonly IUserSettingsRepository _settings = Substitute.For<IUserSettingsRepository>();
    private readonly IDateTimeProvider _dateTime = Substitute.For<IDateTimeProvider>();
    private readonly GoalEstimationRecalculator _sut;

    public GoalEstimationRecalculatorTests()
    {
        _dateTime.UtcNow.Returns(Now);
        _sut = new GoalEstimationRecalculator(_repository, _settings, _dateTime);
    }

    [Fact]
    public async Task RecalculateAsync_DeadlineMovedLater_AddsMissingMonthsAndSplitsTheRemainder()
    {
        // Arrange
        var goal = NewGoal(target: 3000m, current: 600m, deadline: new DateTimeOffset(2027, 2, 10, 0, 0, 0, TimeSpan.Zero));
        var december = Estimation(1, new DateTimeOffset(2026, 12, 10, 8, 0, 0, TimeSpan.Zero), 100m);
        december.CapitalId = 7;
        december.OrderIndex = 2;
        Returns(december);

        // Act
        var changes = await _sut.RecalculateAsync(goal, "alice", CancellationToken.None);

        // Assert
        changes.Should().Be(3);
        december.BudgetAmount.Should().Be(800m);
        december.BudgetCurrency.Should().Be(CurrencyType.USD);
        _repository.Received(1).Create(Arg.Is<BudgetEstimation>(e =>
            e.PlannedFor == new DateTimeOffset(2027, 1, 10, 8, 0, 0, TimeSpan.Zero) &&
            e.BudgetAmount == 800m &&
            e.BudgetCurrency == CurrencyType.USD &&
            e.GoalId == 5 &&
            e.CapitalId == 7 &&
            e.OrderIndex == 2 &&
            e.Description == "Goal: Car" &&
            e.CreatedBy == "alice"));
        _repository.Received(1).Create(Arg.Is<BudgetEstimation>(e =>
            e.PlannedFor == new DateTimeOffset(2027, 2, 10, 8, 0, 0, TimeSpan.Zero) && e.BudgetAmount == 800m));
        _repository.DidNotReceive().Delete(Arg.Any<BudgetEstimation>());
    }

    [Fact]
    public async Task RecalculateAsync_DeadlineMovedEarlier_RemovesMonthsAfterItAndRaisesTheRest()
    {
        // Arrange
        var goal = NewGoal(target: 2000m, current: 0m, deadline: new DateTimeOffset(2027, 1, 20, 0, 0, 0, TimeSpan.Zero));
        var december = Estimation(1, new DateTimeOffset(2026, 12, 10, 8, 0, 0, TimeSpan.Zero), 500m);
        var january = Estimation(2, new DateTimeOffset(2027, 1, 10, 8, 0, 0, TimeSpan.Zero), 500m);
        var february = Estimation(3, new DateTimeOffset(2027, 2, 10, 8, 0, 0, TimeSpan.Zero), 500m);
        var march = Estimation(4, new DateTimeOffset(2027, 3, 10, 8, 0, 0, TimeSpan.Zero), 500m);
        Returns(december, january, february, march);

        // Act
        var changes = await _sut.RecalculateAsync(goal, "alice", CancellationToken.None);

        // Assert
        changes.Should().Be(4);
        december.BudgetAmount.Should().Be(1000m);
        january.BudgetAmount.Should().Be(1000m);
        february.BudgetAmount.Should().Be(500m);
        march.BudgetAmount.Should().Be(500m);
        _repository.Received(1).Delete(february);
        _repository.Received(1).Delete(march);
        _repository.DidNotReceive().Delete(december);
        _repository.DidNotReceive().Delete(january);
        _repository.DidNotReceive().Create(Arg.Any<BudgetEstimation>());
    }

    [Fact]
    public async Task RecalculateAsync_BalanceIncreased_LowersEachMonthRoundingUp()
    {
        // Arrange
        var goal = NewGoal(target: 1000m, current: 0m, deadline: new DateTimeOffset(2027, 2, 28, 0, 0, 0, TimeSpan.Zero));
        var december = Estimation(1, new DateTimeOffset(2026, 12, 10, 8, 0, 0, TimeSpan.Zero), 400m);
        var january = Estimation(2, new DateTimeOffset(2027, 1, 10, 8, 0, 0, TimeSpan.Zero), 400m);
        var february = Estimation(3, new DateTimeOffset(2027, 2, 10, 8, 0, 0, TimeSpan.Zero), 400m);
        Returns(december, january, february);

        // Act
        await _sut.RecalculateAsync(goal, "alice", CancellationToken.None);

        // Assert
        december.BudgetAmount.Should().Be(333.34m);
        january.BudgetAmount.Should().Be(333.34m);
        february.BudgetAmount.Should().Be(333.34m);
    }

    [Fact]
    public async Task RecalculateAsync_LastMonthPastTheDeadlineDay_UsesTheDeadline()
    {
        // Arrange
        var deadline = new DateTimeOffset(2027, 1, 10, 0, 0, 0, TimeSpan.Zero);
        var goal = NewGoal(target: 1000m, current: 0m, deadline: deadline);
        Returns(Estimation(1, new DateTimeOffset(2026, 12, 25, 8, 0, 0, TimeSpan.Zero), 1000m));

        // Act
        await _sut.RecalculateAsync(goal, "alice", CancellationToken.None);

        // Assert
        _repository.Received(1).Create(Arg.Is<BudgetEstimation>(e => e.PlannedFor == deadline && e.BudgetAmount == 500m));
    }

    [Fact]
    public async Task RecalculateAsync_PastMonthEstimation_IsLeftAlone()
    {
        // Arrange
        var goal = NewGoal(target: 1200m, current: 0m, deadline: new DateTimeOffset(2027, 1, 20, 0, 0, 0, TimeSpan.Zero));
        var november = Estimation(1, new DateTimeOffset(2026, 11, 10, 8, 0, 0, TimeSpan.Zero), 700m);
        var december = Estimation(2, new DateTimeOffset(2026, 12, 10, 8, 0, 0, TimeSpan.Zero), 700m);
        Returns(november, december);

        // Act
        await _sut.RecalculateAsync(goal, "alice", CancellationToken.None);

        // Assert
        november.BudgetAmount.Should().Be(700m);
        december.BudgetAmount.Should().Be(600m);
        _repository.Received(1).Create(Arg.Is<BudgetEstimation>(e => e.PlannedFor == new DateTimeOffset(2027, 1, 10, 8, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public async Task RecalculateAsync_DeadlineBeforeTheFirstOpenMonth_KeepsOneEstimationWithTheWholeRemainder()
    {
        // Arrange
        var goal = NewGoal(target: 900m, current: 100m, deadline: new DateTimeOffset(2026, 11, 30, 0, 0, 0, TimeSpan.Zero));
        var december = Estimation(1, new DateTimeOffset(2026, 12, 10, 8, 0, 0, TimeSpan.Zero), 100m);
        var january = Estimation(2, new DateTimeOffset(2027, 1, 10, 8, 0, 0, TimeSpan.Zero), 100m);
        Returns(december, january);

        // Act
        await _sut.RecalculateAsync(goal, "alice", CancellationToken.None);

        // Assert
        december.BudgetAmount.Should().Be(800m);
        _repository.Received(1).Delete(january);
        _repository.DidNotReceive().Create(Arg.Any<BudgetEstimation>());
    }

    [Fact]
    public async Task RecalculateAsync_GoalCurrencyChanged_MovesTheEstimationsToIt()
    {
        // Arrange
        var goal = NewGoal(target: 600m, current: 0m, deadline: new DateTimeOffset(2026, 12, 30, 0, 0, 0, TimeSpan.Zero));
        goal.Currency = CurrencyType.EUR;
        var december = Estimation(1, new DateTimeOffset(2026, 12, 10, 8, 0, 0, TimeSpan.Zero), 600m);
        Returns(december);

        // Act
        var changes = await _sut.RecalculateAsync(goal, "alice", CancellationToken.None);

        // Assert
        changes.Should().Be(1);
        december.BudgetAmount.Should().Be(600m);
        december.BudgetCurrency.Should().Be(CurrencyType.EUR);
    }

    [Fact]
    public async Task RecalculateAsync_GoalFullyFunded_SetsEveryOpenMonthToZero()
    {
        // Arrange
        var goal = NewGoal(target: 1000m, current: 1500m, deadline: new DateTimeOffset(2027, 1, 20, 0, 0, 0, TimeSpan.Zero));
        var december = Estimation(1, new DateTimeOffset(2026, 12, 10, 8, 0, 0, TimeSpan.Zero), 500m);
        var january = Estimation(2, new DateTimeOffset(2027, 1, 10, 8, 0, 0, TimeSpan.Zero), 500m);
        Returns(december, january);

        // Act
        await _sut.RecalculateAsync(goal, "alice", CancellationToken.None);

        // Assert
        december.BudgetAmount.Should().Be(0m);
        january.BudgetAmount.Should().Be(0m);
    }

    [Fact]
    public async Task RecalculateAsync_UserTimeZone_DecidesWhichMonthAnEstimationBelongsTo()
    {
        // Arrange
        _settings.GetAsync("alice", Arg.Any<CancellationToken>()).Returns(new UserSettingsEntity { TimeZoneId = "Pacific/Auckland" });
        var goal = NewGoal(target: 600m, current: 0m, deadline: new DateTimeOffset(2027, 1, 20, 0, 0, 0, TimeSpan.Zero));
        var lateNovember = Estimation(1, new DateTimeOffset(2026, 11, 30, 23, 0, 0, TimeSpan.Zero), 300m);
        Returns(lateNovember);

        // Act
        await _sut.RecalculateAsync(goal, "alice", CancellationToken.None);

        // Assert
        lateNovember.BudgetAmount.Should().Be(300m);
        _repository.Received(1).Create(Arg.Is<BudgetEstimation>(e => e.BudgetAmount == 300m));
    }

    [Fact]
    public async Task RecalculateAsync_NoDeadline_DoesNothing()
    {
        // Arrange
        var goal = NewGoal(target: 1000m, current: 0m, deadline: null);

        // Act
        var changes = await _sut.RecalculateAsync(goal, "alice", CancellationToken.None);

        // Assert
        changes.Should().Be(0);
        await _repository.DidNotReceive().GetAllAsync(Arg.Any<OpenGoalEstimationsSpecification>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecalculateAsync_CompletedGoal_DoesNothing()
    {
        // Arrange
        var goal = NewGoal(target: 1000m, current: 1000m, deadline: new DateTimeOffset(2027, 1, 20, 0, 0, 0, TimeSpan.Zero));
        goal.IsCompleted = true;

        // Act
        var changes = await _sut.RecalculateAsync(goal, "alice", CancellationToken.None);

        // Assert
        changes.Should().Be(0);
        await _repository.DidNotReceive().GetAllAsync(Arg.Any<OpenGoalEstimationsSpecification>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RecalculateAsync_NoOpenEstimations_DoesNothing()
    {
        // Arrange
        var goal = NewGoal(target: 1000m, current: 0m, deadline: new DateTimeOffset(2027, 1, 20, 0, 0, 0, TimeSpan.Zero));
        Returns();

        // Act
        var changes = await _sut.RecalculateAsync(goal, "alice", CancellationToken.None);

        // Assert
        changes.Should().Be(0);
        _repository.DidNotReceive().Create(Arg.Any<BudgetEstimation>());
        _repository.DidNotReceive().Delete(Arg.Any<BudgetEstimation>());
    }

    [Fact]
    public async Task RecalculateAsync_AlreadyUpToDate_ChangesNothing()
    {
        // Arrange
        var goal = NewGoal(target: 1000m, current: 0m, deadline: new DateTimeOffset(2027, 1, 20, 0, 0, 0, TimeSpan.Zero));
        Returns(
            Estimation(1, new DateTimeOffset(2026, 12, 10, 8, 0, 0, TimeSpan.Zero), 500m),
            Estimation(2, new DateTimeOffset(2027, 1, 10, 8, 0, 0, TimeSpan.Zero), 500m));

        // Act
        var changes = await _sut.RecalculateAsync(goal, "alice", CancellationToken.None);

        // Assert
        changes.Should().Be(0);
        _repository.DidNotReceive().Create(Arg.Any<BudgetEstimation>());
        _repository.DidNotReceive().Delete(Arg.Any<BudgetEstimation>());
    }

    [Theory]
    [InlineData(1000, 0, 3, 333.34)]
    [InlineData(1000, 250, 3, 250)]
    [InlineData(100, 500, 2, 0)]
    [InlineData(100, 0, 0, 100)]
    public void MonthlyAmount_SplitsTheRemainderAndRoundsUp(
        double target,
        double current,
        int months,
        double expected)
    {
        // Arrange
        var goal = NewGoal((decimal)target, (decimal)current, null);

        // Act
        var amount = GoalEstimationRecalculator.MonthlyAmount(goal, months);

        // Assert
        amount.Should().Be((decimal)expected);
    }

    private static Goal NewGoal(
        decimal target,
        decimal current,
        DateTimeOffset? deadline)
        => new(5)
        {
            Title = "Car",
            TargetAmount = target,
            CurrentAmount = current,
            Currency = CurrencyType.USD,
            Deadline = deadline
        };

    private static BudgetEstimation Estimation(
        int id,
        DateTimeOffset plannedFor,
        decimal amount)
        => new(id)
        {
            Description = "Goal: Car",
            BudgetAmount = amount,
            BudgetCurrency = CurrencyType.USD,
            PlannedFor = plannedFor,
            GoalId = 5,
            CreatedBy = "alice"
        };

    private void Returns(params BudgetEstimation[] estimations)
        => _repository
            .GetAllAsync(Arg.Any<OpenGoalEstimationsSpecification>(), Arg.Any<CancellationToken>())
            .Returns((IEnumerable<BudgetEstimation>)estimations);
}
