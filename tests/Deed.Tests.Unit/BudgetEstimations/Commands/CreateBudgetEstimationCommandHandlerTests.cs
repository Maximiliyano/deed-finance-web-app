using Deed.Application.Auth;
using Deed.Application.BudgetEstimations.Commands.Create;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.BudgetEstimations.Commands;

public sealed class CreateBudgetEstimationCommandHandlerTests
{
    private readonly IUser _userMock = Substitute.For<IUser>();
    private readonly IBudgetEstimationRepository _repositoryMock = Substitute.For<IBudgetEstimationRepository>();
    private readonly IUnitOfWork _unitOfWorkMock = Substitute.For<IUnitOfWork>();

    private readonly CreateBudgetEstimationCommandHandler _handler;

    public CreateBudgetEstimationCommandHandlerTests()
    {
        _userMock.IsAuthenticated.Returns(true);
        _handler = new CreateBudgetEstimationCommandHandler(_userMock, _repositoryMock, _unitOfWorkMock);
    }

    [Fact]
    public async Task Handle_CreateValidEstimation_ReturnsSuccess()
    {
        // Arrange
        var command = new CreateBudgetEstimationCommand(
            "Groceries  ", 500m, nameof(CurrencyType.UAH), 1);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Errors.Should().OnlyContain(c => c.Equals(Error.None));

        _repositoryMock.Received(1).Create(Arg.Is<BudgetEstimation>(e =>
            e.Description == "Groceries" &&
            e.BudgetAmount == 500m &&
            e.BudgetCurrency == CurrencyType.UAH &&
            e.CapitalId == 1
        ));

        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenPlannedForIsGiven_StoresIt()
    {
        // Arrange
        var plannedFor = new DateTimeOffset(2026, 12, 15, 0, 0, 0, TimeSpan.Zero);
        var command = new CreateBudgetEstimationCommand(
            "Gifts", 300m, nameof(CurrencyType.UAH), null, plannedFor);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _repositoryMock.Received(1).Create(Arg.Is<BudgetEstimation>(e => e.PlannedFor == plannedFor));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Handle_StoresTheRepeatMonthlyFlag(bool repeat)
    {
        // Arrange
        var command = new CreateBudgetEstimationCommand(
            "Rent", 300m, nameof(CurrencyType.UAH), null, RepeatMonthly: repeat);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _repositoryMock.Received(1).Create(Arg.Is<BudgetEstimation>(e => e.RepeatMonthly == repeat));
    }

    [Fact]
    public async Task Handle_WhenPlannedForIsMissing_DefaultsToNow()
    {
        // Arrange
        var before = DateTimeOffset.UtcNow;
        var command = new CreateBudgetEstimationCommand(
            "Rent", 1000m, nameof(CurrencyType.UAH), null);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _repositoryMock.Received(1).Create(Arg.Is<BudgetEstimation>(e => e.PlannedFor >= before));
    }

    [Fact]
    public async Task Handle_CreateEstimationWithoutCapital_ReturnsSuccess()
    {
        // Arrange
        var command = new CreateBudgetEstimationCommand(
            "Rent", 1000m, nameof(CurrencyType.USD), null);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();

        _repositoryMock.Received(1).Create(Arg.Is<BudgetEstimation>(e =>
            e.CapitalId == null
        ));
    }
}
