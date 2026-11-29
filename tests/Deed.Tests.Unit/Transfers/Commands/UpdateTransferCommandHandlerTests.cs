using Deed.Application.Auth;
using Deed.Application.Transfers.Commands.Update;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.Transfers.Commands;

public sealed class UpdateTransferCommandHandlerTests
{
    private readonly ITransferRepository _transferRepository = Substitute.For<ITransferRepository>();
    private readonly ICapitalRepository _capitalRepository = Substitute.For<ICapitalRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IUser _user = Substitute.For<IUser>();
    private readonly UpdateTransferCommandHandler _handler;

    public UpdateTransferCommandHandlerTests()
    {
        _user.Id.Returns("testuser");
        _handler = new UpdateTransferCommandHandler(_transferRepository, _capitalRepository, _unitOfWork, _user);
    }

    [Fact]
    public async Task Handle_WhenAmountsChange_ReappliesBalances()
    {
        // Arrange
        Transfer transfer = new()
            { Amount = 100m, DestinationAmount = 250m, SourceCapitalId = 1, DestinationCapitalId = 2 };
        Capital source = new() { Name = "Cash", Balance = 900m, Currency = CurrencyType.UAH, CreatedBy = "testuser" };
        Capital dest = new() { Name = "Bank", Balance = 750m, Currency = CurrencyType.USD, CreatedBy = "testuser" };
        SetupCapitals((1, source), (2, dest));
        SetupTransfer(transfer);

        // Act
        Result result = await _handler.Handle(new UpdateTransferCommand(5, 1, 2, 120m, 300m), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        source.Balance.Should().Be(880m);
        dest.Balance.Should().Be(800m);
        transfer.Amount.Should().Be(120m);
        transfer.DestinationAmount.Should().Be(300m);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenCapitalsChange_MovesBalancesBetweenCapitals()
    {
        // Arrange
        Transfer transfer = new()
            { Amount = 100m, DestinationAmount = 100m, SourceCapitalId = 1, DestinationCapitalId = 2 };
        Capital oldSource = new() { Name = "Cash", Balance = 900m, Currency = CurrencyType.UAH, CreatedBy = "testuser" };
        Capital oldDest = new() { Name = "Bank", Balance = 600m, Currency = CurrencyType.UAH, CreatedBy = "testuser" };
        Capital newDest = new() { Name = "Savings", Balance = 50m, Currency = CurrencyType.UAH, CreatedBy = "testuser" };
        SetupCapitals((1, oldSource), (2, oldDest), (3, newDest));
        SetupTransfer(transfer);

        // Act
        Result result = await _handler.Handle(new UpdateTransferCommand(5, 1, 3, 100m, 100m), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        oldSource.Balance.Should().Be(900m);
        oldDest.Balance.Should().Be(500m);
        newDest.Balance.Should().Be(150m);
        transfer.DestinationCapitalId.Should().Be(3);
    }

    [Fact]
    public async Task Handle_WhenNothingChanged_DoesNotSave()
    {
        // Arrange
        Transfer transfer = new()
            { Amount = 100m, DestinationAmount = 250m, SourceCapitalId = 1, DestinationCapitalId = 2 };
        SetupTransfer(transfer);

        // Act
        Result result = await _handler.Handle(new UpdateTransferCommand(5, 1, 2, 100m, 250m), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        await _capitalRepository.DidNotReceive()
            .GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenTransferNotFound_ReturnsFailure()
    {
        // Arrange
        _transferRepository.GetAsync(Arg.Any<ISpecification<Transfer>>(), Arg.Any<CancellationToken>())
            .Returns((Transfer?)null);

        // Act
        Result result = await _handler.Handle(new UpdateTransferCommand(99, 1, 2, 10m, 10m), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenNewCapitalNotFound_ReturnsFailureAndKeepsBalances()
    {
        // Arrange
        Transfer transfer = new()
            { Amount = 100m, DestinationAmount = 100m, SourceCapitalId = 1, DestinationCapitalId = 2 };
        Capital source = new() { Name = "Cash", Balance = 900m, Currency = CurrencyType.UAH, CreatedBy = "testuser" };
        Capital dest = new() { Name = "Bank", Balance = 600m, Currency = CurrencyType.UAH, CreatedBy = "testuser" };
        SetupCapitals((1, source), (2, dest));
        SetupTransfer(transfer);

        // Act
        Result result = await _handler.Handle(new UpdateTransferCommand(5, 1, 3, 100m, 100m), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        source.Balance.Should().Be(900m);
        dest.Balance.Should().Be(600m);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenSourceEqualsDestination_ReturnsFailure()
    {
        // Arrange
        // Act
        Result result = await _handler.Handle(new UpdateTransferCommand(5, 1, 1, 10m, 10m), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        await _transferRepository.DidNotReceive()
            .GetAsync(Arg.Any<ISpecification<Transfer>>(), Arg.Any<CancellationToken>());
    }

    private void SetupTransfer(Transfer transfer) =>
        _transferRepository.GetAsync(Arg.Any<ISpecification<Transfer>>(), Arg.Any<CancellationToken>())
            .Returns(transfer);

    private void SetupCapitals(params (int Id, Capital Capital)[] capitals)
    {
        var byId = capitals.ToDictionary(c => c.Id, c => c.Capital);

        _capitalRepository.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                var spec = call.Arg<ISpecification<Capital>>();
                var predicate = spec.Criteria!.Compile();

                foreach (var (id, capital) in byId)
                {
                    capital.Id = id;
                }

                return byId.Values.SingleOrDefault(predicate);
            });
    }
}
