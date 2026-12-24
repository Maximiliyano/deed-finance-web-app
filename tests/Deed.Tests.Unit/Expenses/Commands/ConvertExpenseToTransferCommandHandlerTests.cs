using Deed.Application.Auth;
using Deed.Application.Expenses.Commands.ConvertToTransfer;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.Expenses.Commands;

public sealed class ConvertExpenseToTransferCommandHandlerTests
{
    private readonly IUser _user = Substitute.For<IUser>();
    private readonly IExpenseRepository _expenses = Substitute.For<IExpenseRepository>();
    private readonly ICapitalRepository _capitals = Substitute.For<ICapitalRepository>();
    private readonly ITransferRepository _transfers = Substitute.For<ITransferRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly ConvertExpenseToTransferCommandHandler _sut;
    private readonly Capital _wallet = new(1) { Name = "Wallet", Balance = 800m, Currency = CurrencyType.UAH };
    private readonly Capital _savings = new(2) { Name = "Savings", Balance = 500m, Currency = CurrencyType.UAH };
    private readonly Expense _expense = new(7) { Amount = 200m, PaymentDate = DateTimeOffset.UtcNow, CategoryId = 3, CapitalId = 1, BankExternalId = "mono:1" };

    public ConvertExpenseToTransferCommandHandlerTests()
    {
        _user.IsAuthenticated.Returns(true);
        _user.Id.Returns("owner");
        _expenses.GetAsync(Arg.Any<ISpecification<Expense>>(), Arg.Any<CancellationToken>()).Returns(_expense);
        _capitals.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(_wallet, _savings);

        _sut = new ConvertExpenseToTransferCommandHandler(_user, _expenses, _capitals, _transfers, _unitOfWork);
    }

    [Fact]
    public async Task Handle_Recalculating_DeletesTheExpenseAndMovesOnlyTheOtherCapital()
    {
        // Arrange
        // Act
        Result<int> result = await _sut.Handle(new ConvertExpenseToTransferCommand(7, 2, null, false), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _wallet.Balance.Should().Be(800m);
        _savings.Balance.Should().Be(700m);
        _expenses.Received(1).Delete(_expense);
        _transfers.Received(1).Create(Arg.Is<Transfer>(t =>
            t.SourceCapitalId == 1 && t.DestinationCapitalId == 2 && t.Amount == 200m && t.DestinationAmount == 200m && t.BankExternalId == "mono:1"));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_KeepingBalances_ChangesNoBalance()
    {
        // Arrange
        // Act
        Result<int> result = await _sut.Handle(new ConvertExpenseToTransferCommand(7, 2, null, true), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _wallet.Balance.Should().Be(800m);
        _savings.Balance.Should().Be(500m);
        _expenses.Received(1).Delete(_expense);
    }

    [Fact]
    public async Task Handle_ExpenseNotFound_ReturnsNotFoundAndSavesNothing()
    {
        // Arrange
        _expenses.GetAsync(Arg.Any<ISpecification<Expense>>(), Arg.Any<CancellationToken>()).Returns((Expense?)null);

        // Act
        Result<int> result = await _sut.Handle(new ConvertExpenseToTransferCommand(7, 2, null, false), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        _transfers.DidNotReceive().Create(Arg.Any<Transfer>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_OtherCapitalNotFound_ReturnsNotFoundAndSavesNothing()
    {
        // Arrange
        _capitals.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(_wallet, (Capital?)null);

        // Act
        Result<int> result = await _sut.Handle(new ConvertExpenseToTransferCommand(7, 2, null, false), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        _expenses.DidNotReceive().Delete(Arg.Any<Expense>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_UtilityBillExpense_IsRejected()
    {
        // Arrange
        _expense.UtilityBillId = 4;

        // Act
        Result<int> result = await _sut.Handle(new ConvertExpenseToTransferCommand(7, 2, null, false), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.HttpClient.InvalidOperation);
        _expenses.DidNotReceive().Delete(Arg.Any<Expense>());
    }

    [Fact]
    public async Task Handle_ManagedOtherCapitalWhileRecalculating_IsRejectedAndNothingIsSaved()
    {
        // Arrange
        _savings.IsManaged = true;

        // Act
        Result<int> result = await _sut.Handle(new ConvertExpenseToTransferCommand(7, 2, null, false), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Capital.Managed);
        _savings.Balance.Should().Be(500m);
        _expenses.DidNotReceive().Delete(Arg.Any<Expense>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
