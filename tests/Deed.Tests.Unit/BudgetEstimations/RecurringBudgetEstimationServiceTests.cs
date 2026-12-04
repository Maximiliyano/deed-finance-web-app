using System.Globalization;
using Deed.Application.BudgetEstimations.Recurring;
using Deed.Application.BudgetEstimations.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;
using UserSettingsEntity = Deed.Domain.Entities.UserSettings;

namespace Deed.Tests.Unit.BudgetEstimations;

public sealed class RecurringBudgetEstimationServiceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 0, 10, 0, TimeSpan.Zero);

    private readonly IBudgetEstimationRepository _repository = Substitute.For<IBudgetEstimationRepository>();
    private readonly IUserSettingsRepository _settings = Substitute.For<IUserSettingsRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IDateTimeProvider _dateTime = Substitute.For<IDateTimeProvider>();
    private readonly RecurringBudgetEstimationService _sut;

    public RecurringBudgetEstimationServiceTests()
    {
        _dateTime.UtcNow.Returns(Now);
        _sut = new RecurringBudgetEstimationService(_repository, _settings, _unitOfWork, _dateTime);
    }

    [Fact]
    public async Task CreateDueAsync_RepeatingEstimationFromAnEarlierMonth_CopiesItAndMovesTheFlag()
    {
        // Arrange
        var source = Source(1, new DateTimeOffset(2026, 11, 20, 8, 0, 0, TimeSpan.Zero), "alice");
        source.CapitalId = 7;
        source.OrderIndex = 3;
        source.IsCompleted = true;
        Returns(source);

        // Act
        var created = await _sut.CreateDueAsync(CancellationToken.None);

        // Assert
        created.Should().Be(1);
        source.RepeatMonthly.Should().BeFalse();
        _repository.Received(1).Create(Arg.Is<BudgetEstimation>(e =>
            e.Description == "Rent" &&
            e.BudgetAmount == 500m &&
            e.BudgetCurrency == CurrencyType.UAH &&
            e.CapitalId == 7 &&
            e.OrderIndex == 3 &&
            !e.IsCompleted &&
            e.RepeatMonthly &&
            e.CreatedBy == "alice" &&
            e.PlannedFor == new DateTimeOffset(2026, 12, 20, 8, 0, 0, TimeSpan.Zero)));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateDueAsync_EstimationAlreadyInTheCurrentMonth_IsLeftAlone()
    {
        // Arrange
        var source = Source(1, new DateTimeOffset(2026, 12, 1, 0, 5, 0, TimeSpan.Zero), "alice");
        Returns(source);

        // Act
        var created = await _sut.CreateDueAsync(CancellationToken.None);

        // Assert
        created.Should().Be(0);
        source.RepeatMonthly.Should().BeTrue();
        _repository.DidNotReceive().Create(Arg.Any<BudgetEstimation>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateDueAsync_NothingRepeats_DoesNotTouchTheStorage()
    {
        // Arrange
        Returns();

        // Act
        var created = await _sut.CreateDueAsync(CancellationToken.None);

        // Assert
        created.Should().Be(0);
        await _settings.DidNotReceive().GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateDueAsync_SeveralMonthsMissed_CreatesOnlyTheCurrentMonth()
    {
        // Arrange
        var source = Source(1, new DateTimeOffset(2026, 8, 5, 0, 0, 0, TimeSpan.Zero), "alice");
        Returns(source);

        // Act
        var created = await _sut.CreateDueAsync(CancellationToken.None);

        // Assert
        created.Should().Be(1);
        _repository.Received(1).Create(Arg.Is<BudgetEstimation>(e => e.PlannedFor == new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public async Task CreateDueAsync_UserWhoseMonthHasNotChangedYet_IsLeftAlone()
    {
        // Arrange
        var source = Source(1, new DateTimeOffset(2026, 11, 10, 0, 0, 0, TimeSpan.Zero), "ann");
        _dateTime.UtcNow.Returns(new DateTimeOffset(2026, 12, 1, 3, 0, 0, TimeSpan.Zero));
        _settings.GetAsync("ann", Arg.Any<CancellationToken>()).Returns(new UserSettingsEntity { TimeZoneId = "Pacific/Honolulu" });
        Returns(source);

        // Act
        var created = await _sut.CreateDueAsync(CancellationToken.None);

        // Assert
        created.Should().Be(0);
        source.RepeatMonthly.Should().BeTrue();
        _repository.DidNotReceive().Create(Arg.Any<BudgetEstimation>());
    }

    [Fact]
    public async Task CreateDueAsync_UserWhoseMonthHasChanged_GetsTheCopyAtTheirLocalTime()
    {
        // Arrange
        var source = Source(1, new DateTimeOffset(2026, 11, 10, 0, 0, 0, TimeSpan.Zero), "ann");
        _dateTime.UtcNow.Returns(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));
        _settings.GetAsync("ann", Arg.Any<CancellationToken>()).Returns(new UserSettingsEntity { TimeZoneId = "Pacific/Honolulu" });
        Returns(source);

        // Act
        var created = await _sut.CreateDueAsync(CancellationToken.None);

        // Assert
        created.Should().Be(1);
        source.RepeatMonthly.Should().BeFalse();
        _repository.Received(1).Create(Arg.Is<BudgetEstimation>(e => e.PlannedFor == new DateTimeOffset(2026, 12, 10, 0, 0, 0, TimeSpan.Zero)));
    }

    [Fact]
    public async Task CreateDueAsync_TwoEstimationsOfOneUser_LoadsTheSettingsOnce()
    {
        // Arrange
        Returns(
            Source(1, new DateTimeOffset(2026, 11, 3, 0, 0, 0, TimeSpan.Zero), "alice"),
            Source(2, new DateTimeOffset(2026, 11, 4, 0, 0, 0, TimeSpan.Zero), "alice"));

        // Act
        var created = await _sut.CreateDueAsync(CancellationToken.None);

        // Assert
        created.Should().Be(2);
        await _settings.Received(1).GetAsync("alice", Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("2026-01-31T10:00:00+00:00", "2026-02-15T00:00:00+00:00", "2026-02-28T10:00:00+00:00")]
    [InlineData("2026-12-31T23:30:00+00:00", "2027-01-01T00:10:00+00:00", "2027-01-31T23:30:00+00:00")]
    [InlineData("2026-11-30T09:00:00+00:00", "2026-12-01T00:10:00+00:00", "2026-12-30T09:00:00+00:00")]
    public void NextOccurrence_NewMonth_KeepsTheDayClampedToTheMonthLength(
        string planned,
        string now,
        string expected)
    {
        // Arrange
        // Act
        var result = RecurringBudgetEstimationService.NextOccurrence(DateTimeOffset.Parse(planned, CultureInfo.InvariantCulture), DateTimeOffset.Parse(now, CultureInfo.InvariantCulture), TimeZoneInfo.Utc);

        // Assert
        result.Should().Be(DateTimeOffset.Parse(expected, CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData("2026-12-01T00:00:00+00:00", "2026-12-31T23:59:00+00:00")]
    [InlineData("2026-12-20T00:00:00+00:00", "2026-12-21T00:00:00+00:00")]
    [InlineData("2027-01-10T00:00:00+00:00", "2026-12-21T00:00:00+00:00")]
    public void NextOccurrence_SameOrLaterMonth_ReturnsNull(
        string planned,
        string now)
    {
        // Arrange
        // Act
        var result = RecurringBudgetEstimationService.NextOccurrence(DateTimeOffset.Parse(planned, CultureInfo.InvariantCulture), DateTimeOffset.Parse(now, CultureInfo.InvariantCulture), TimeZoneInfo.Utc);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void NextOccurrence_LocalMidnightOfTheFirst_StaysOnTheFirstOfTheNextMonth()
    {
        // Arrange
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Pacific/Honolulu");
        var planned = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.FromHours(-10));
        var now = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.FromHours(-10));

        // Act
        var result = RecurringBudgetEstimationService.NextOccurrence(planned, now, zone);

        // Assert
        result.Should().Be(new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.FromHours(-10)));
    }

    private void Returns(params BudgetEstimation[] sources)
        => _repository
            .GetAllAsync(Arg.Any<RecurringBudgetEstimationsSpecification>(), Arg.Any<CancellationToken>())
            .Returns(sources);

    private static BudgetEstimation Source(
        int id,
        DateTimeOffset plannedFor,
        string owner)
        => new(id)
        {
            Description = "Rent",
            BudgetAmount = 500m,
            BudgetCurrency = CurrencyType.UAH,
            PlannedFor = plannedFor,
            RepeatMonthly = true,
            CreatedBy = owner
        };
}
