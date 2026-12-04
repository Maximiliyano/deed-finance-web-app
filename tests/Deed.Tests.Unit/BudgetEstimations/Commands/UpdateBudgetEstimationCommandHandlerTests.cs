using Deed.Application.Auth;
using Deed.Application.BudgetEstimations.Commands.Update;
using Deed.Application.BudgetEstimations.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.BudgetEstimations.Commands;

public sealed class UpdateBudgetEstimationCommandHandlerTests
{
    private readonly IBudgetEstimationRepository _repositoryMock = Substitute.For<IBudgetEstimationRepository>();
    private readonly IUnitOfWork _unitOfWorkMock = Substitute.For<IUnitOfWork>();
    private readonly IUser _userMock = Substitute.For<IUser>();

    private readonly UpdateBudgetEstimationCommandHandler _handler;

    public UpdateBudgetEstimationCommandHandlerTests()
    {
        _userMock.Id.Returns("testuser");
        _handler = new UpdateBudgetEstimationCommandHandler(_repositoryMock, _unitOfWorkMock, _userMock);
    }

    [Fact]
    public async Task Handle_WhenEstimationExists_ReturnsSuccess()
    {
        // Arrange
        var estimation = new BudgetEstimation(1)
        {
            Description = "Old",
            BudgetAmount = 500m,
            BudgetCurrency = CurrencyType.UAH,
        };
        var command = new UpdateBudgetEstimationCommand(
            1, "New Description", 1000m, nameof(CurrencyType.USD), 2, false);

        _repositoryMock.GetAsync(Arg.Any<BudgetEstimationByIdSpecification>()).Returns(estimation);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();

        estimation.Description.Should().Be("New Description");
        estimation.BudgetAmount.Should().Be(1000m);
        estimation.BudgetCurrency.Should().Be(CurrencyType.USD);
        estimation.CapitalId.Should().Be(2);

        _repositoryMock.Received(1).Update(estimation);
        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenPlannedForChanges_UpdatesIt()
    {
        // Arrange
        var estimation = new BudgetEstimation(1)
        {
            Description = "Rent",
            BudgetAmount = 500m,
            BudgetCurrency = CurrencyType.UAH,
            PlannedFor = new DateTimeOffset(2026, 11, 10, 0, 0, 0, TimeSpan.Zero)
        };
        var plannedFor = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        var command = new UpdateBudgetEstimationCommand(
            1, "Rent", 500m, nameof(CurrencyType.UAH), null, false, plannedFor);

        _repositoryMock.GetAsync(Arg.Any<BudgetEstimationByIdSpecification>()).Returns(estimation);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        estimation.PlannedFor.Should().Be(plannedFor);
        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenPlannedForIsMissing_KeepsTheStoredDate()
    {
        // Arrange
        var stored = new DateTimeOffset(2026, 11, 10, 0, 0, 0, TimeSpan.Zero);
        var estimation = new BudgetEstimation(1)
        {
            Description = "Rent",
            BudgetAmount = 500m,
            BudgetCurrency = CurrencyType.UAH,
            PlannedFor = stored
        };
        var command = new UpdateBudgetEstimationCommand(
            1, "Rent", 700m, nameof(CurrencyType.UAH), null, false);

        _repositoryMock.GetAsync(Arg.Any<BudgetEstimationByIdSpecification>()).Returns(estimation);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        estimation.BudgetAmount.Should().Be(700m);
        estimation.PlannedFor.Should().Be(stored);
    }

    [Fact]
    public async Task Handle_WhenRepeatMonthlyIsSwitchedOn_StoresIt()
    {
        // Arrange
        var estimation = new BudgetEstimation(1)
        {
            Description = "Rent",
            BudgetAmount = 500m,
            BudgetCurrency = CurrencyType.UAH
        };
        var command = new UpdateBudgetEstimationCommand(
            1, "Rent", 500m, nameof(CurrencyType.UAH), null, false, RepeatMonthly: true);

        _repositoryMock.GetAsync(Arg.Any<BudgetEstimationByIdSpecification>()).Returns(estimation);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        estimation.RepeatMonthly.Should().BeTrue();
        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenRepeatMonthlyIsMissing_KeepsTheStoredFlag()
    {
        // Arrange
        var estimation = new BudgetEstimation(1)
        {
            Description = "Rent",
            BudgetAmount = 500m,
            BudgetCurrency = CurrencyType.UAH,
            RepeatMonthly = true
        };
        var command = new UpdateBudgetEstimationCommand(
            1, "Rent", 700m, nameof(CurrencyType.UAH), null, false);

        _repositoryMock.GetAsync(Arg.Any<BudgetEstimationByIdSpecification>()).Returns(estimation);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        estimation.BudgetAmount.Should().Be(700m);
        estimation.RepeatMonthly.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_WhenOnlyRepeatMonthlyDiffers_Saves()
    {
        // Arrange
        var estimation = new BudgetEstimation(1)
        {
            Description = "Rent",
            BudgetAmount = 500m,
            BudgetCurrency = CurrencyType.UAH,
            RepeatMonthly = true
        };
        var command = new UpdateBudgetEstimationCommand(
            1, "Rent", 500m, nameof(CurrencyType.UAH), null, false, RepeatMonthly: false);

        _repositoryMock.GetAsync(Arg.Any<BudgetEstimationByIdSpecification>()).Returns(estimation);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        estimation.RepeatMonthly.Should().BeFalse();
        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenNothingChanged_DoesNotSave()
    {
        // Arrange
        var estimation = new BudgetEstimation(1)
        {
            Description = "Rent",
            BudgetAmount = 500m,
            BudgetCurrency = CurrencyType.UAH,
            RepeatMonthly = true
        };
        var command = new UpdateBudgetEstimationCommand(
            1, "Rent", 500m, nameof(CurrencyType.UAH), null, false, RepeatMonthly: true);

        _repositoryMock.GetAsync(Arg.Any<BudgetEstimationByIdSpecification>()).Returns(estimation);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenMarkedAsNotGoingToBeCompleted_StoresIt()
    {
        // Arrange
        var estimation = new BudgetEstimation(1)
        {
            Description = "Rent",
            BudgetAmount = 500m,
            BudgetCurrency = CurrencyType.UAH
        };
        var command = new UpdateBudgetEstimationCommand(
            1, "Rent", 500m, nameof(CurrencyType.UAH), null, false, IsCancelled: true);

        _repositoryMock.GetAsync(Arg.Any<BudgetEstimationByIdSpecification>()).Returns(estimation);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        estimation.IsCancelled.Should().BeTrue();
        estimation.IsCompleted.Should().BeFalse();
        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenACancelledEstimationIsCompleted_ClearsTheCancelledFlag()
    {
        // Arrange
        var estimation = new BudgetEstimation(1)
        {
            Description = "Rent",
            BudgetAmount = 500m,
            BudgetCurrency = CurrencyType.UAH,
            IsCancelled = true
        };
        var command = new UpdateBudgetEstimationCommand(
            1, "Rent", 500m, nameof(CurrencyType.UAH), null, true);

        _repositoryMock.GetAsync(Arg.Any<BudgetEstimationByIdSpecification>()).Returns(estimation);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        estimation.IsCompleted.Should().BeTrue();
        estimation.IsCancelled.Should().BeFalse();
        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenCancelledFlagIsMissingAndNotCompleting_KeepsIt()
    {
        // Arrange
        var estimation = new BudgetEstimation(1)
        {
            Description = "Rent",
            BudgetAmount = 500m,
            BudgetCurrency = CurrencyType.UAH,
            IsCancelled = true
        };
        var command = new UpdateBudgetEstimationCommand(
            1, "Rent", 700m, nameof(CurrencyType.UAH), null, false);

        _repositoryMock.GetAsync(Arg.Any<BudgetEstimationByIdSpecification>()).Returns(estimation);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        estimation.BudgetAmount.Should().Be(700m);
        estimation.IsCancelled.Should().BeTrue();
    }

    [Fact]
    public async Task Handle_WhenTheCancelledEstimationIsSentUnchanged_DoesNotSave()
    {
        // Arrange
        var estimation = new BudgetEstimation(1)
        {
            Description = "Rent",
            BudgetAmount = 500m,
            BudgetCurrency = CurrencyType.UAH,
            IsCancelled = true
        };
        var command = new UpdateBudgetEstimationCommand(
            1, "Rent", 500m, nameof(CurrencyType.UAH), null, false, IsCancelled: true);

        _repositoryMock.GetAsync(Arg.Any<BudgetEstimationByIdSpecification>()).Returns(estimation);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenEstimationNotFound_ReturnsFailure()
    {
        // Arrange
        var command = new UpdateBudgetEstimationCommand(
            99, "Desc", 100m, nameof(CurrencyType.UAH), null, false);

        _repositoryMock.GetAsync(Arg.Any<BudgetEstimationByIdSpecification>()).Returns((BudgetEstimation?)null);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().OnlyContain(e => e == DomainErrors.General.NotFound("budget estimation"));

        _repositoryMock.DidNotReceive().Update(Arg.Any<BudgetEstimation>());
        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
