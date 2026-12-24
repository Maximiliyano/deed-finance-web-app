using Deed.Application.Auth;
using Deed.Application.Incomes.Commands.ConvertToTransfer;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.Incomes.Commands;

public sealed class ConvertIncomeToTransferCommandHandlerTests
{
    private readonly IUser _user = Substitute.For<IUser>();
    private readonly IIncomeRepository _incomes = Substitute.For<IIncomeRepository>();
    private readonly ICapitalRepository _capitals = Substitute.For<ICapitalRepository>();
    private readonly ITransferRepository _transfers = Substitute.For<ITransferRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly ConvertIncomeToTransferCommandHandler _sut;
    private readonly Capital _wallet = new(1) { Name = "Wallet", Balance = 1300m, Currency = CurrencyType.UAH };
    private readonly Capital _savings = new(2) { Name = "Savings", Balance = 500m, Currency = CurrencyType.UAH };
    private readonly Income _income = new(7) { Amount = 300m, PaymentDate = DateTimeOffset.UtcNow, CategoryId = 3, CapitalId = 1 };

    public ConvertIncomeToTransferCommandHandlerTests()
    {
        _user.IsAuthenticated.Returns(true);
        _user.Id.Returns("owner");
        _incomes.GetAsync(Arg.Any<ISpecification<Income>>(), Arg.Any<CancellationToken>()).Returns(_income);
        _capitals.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(_wallet, _savings);

        _sut = new ConvertIncomeToTransferCommandHandler(_user, _incomes, _capitals, _transfers, _unitOfWork);
    }

    [Fact]
    public async Task Handle_Recalculating_TheOtherCapitalIsTheSourceAndLosesTheMoney()
    {
        // Arrange
        // Act
        Result<int> result = await _sut.Handle(new ConvertIncomeToTransferCommand(7, 2, null, false), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _wallet.Balance.Should().Be(1300m);
        _savings.Balance.Should().Be(200m);
        _incomes.Received(1).Delete(_income);
        _transfers.Received(1).Create(Arg.Is<Transfer>(t =>
            t.SourceCapitalId == 2 && t.DestinationCapitalId == 1 && t.Amount == 300m && t.DestinationAmount == 300m));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_KeepingBalances_ChangesNoBalance()
    {
        // Arrange
        // Act
        Result<int> result = await _sut.Handle(new ConvertIncomeToTransferCommand(7, 2, null, true), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _wallet.Balance.Should().Be(1300m);
        _savings.Balance.Should().Be(500m);
    }

    [Fact]
    public async Task Handle_IncomeNotFound_ReturnsNotFoundAndSavesNothing()
    {
        // Arrange
        _incomes.GetAsync(Arg.Any<ISpecification<Income>>(), Arg.Any<CancellationToken>()).Returns((Income?)null);

        // Act
        Result<int> result = await _sut.Handle(new ConvertIncomeToTransferCommand(7, 2, null, false), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        _transfers.DidNotReceive().Create(Arg.Any<Transfer>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_SavingsOnlyOtherCapital_CannotBeTheSource()
    {
        // Arrange
        _savings.OnlyForSavings = true;

        // Act
        Result<int> result = await _sut.Handle(new ConvertIncomeToTransferCommand(7, 2, null, false), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Capital.ForSavingsOnly);
        _incomes.DidNotReceive().Delete(Arg.Any<Income>());
        _savings.Balance.Should().Be(500m);
    }
}
