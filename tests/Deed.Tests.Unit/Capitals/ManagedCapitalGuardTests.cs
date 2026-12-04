using Deed.Application.Auth;
using Deed.Application.Capitals.Commands.Delete;
using Deed.Application.Capitals.Commands.PatchIncludeInTotal;
using Deed.Application.Capitals.Commands.PatchOnlyForSavings;
using Deed.Application.Capitals.Commands.Update;
using Deed.Application.Debts.Commands.Create;
using Deed.Application.Debts.Commands.Update;
using Deed.Application.Exchanges;
using Deed.Application.Expenses.Commands.Create;
using Deed.Application.Expenses.Commands.Delete;
using Deed.Application.Expenses.Commands.Update;
using Deed.Application.Goals.Commands.Fund;
using Deed.Application.Incomes.Commands.Create;
using Deed.Application.Incomes.Commands.Delete;
using Deed.Application.Incomes.Commands.Update;
using Deed.Application.Transfers.Commands.Create;
using Deed.Application.Transfers.Commands.Delete;
using Deed.Application.Transfers.Commands.Update;
using Deed.Application.UtilityBills.Commands.Pay;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.Capitals;

public sealed class ManagedCapitalGuardTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);

    private readonly IUser _user = Substitute.For<IUser>();
    private readonly ICapitalRepository _capitals = Substitute.For<ICapitalRepository>();
    private readonly ITagRepository _tags = Substitute.For<ITagRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IExpenseRepository _expenses = Substitute.For<IExpenseRepository>();
    private readonly IIncomeRepository _incomes = Substitute.For<IIncomeRepository>();
    private readonly ITransferRepository _transfers = Substitute.For<ITransferRepository>();
    private readonly IDebtRepository _debts = Substitute.For<IDebtRepository>();
    private readonly IGoalRepository _goals = Substitute.For<IGoalRepository>();
    private readonly IUtilityBillRepository _bills = Substitute.For<IUtilityBillRepository>();
    private readonly IExchangeRateProvider _exchange = Substitute.For<IExchangeRateProvider>();

    private readonly Capital _managed = new(1) { Name = "Mono", Balance = 100m, Currency = CurrencyType.UAH, IsManaged = true, BankConnectionId = 7, CreatedBy = "owner" };
    private readonly Capital _regular = new(2) { Name = "Cash", Balance = 100m, Currency = CurrencyType.UAH, CreatedBy = "owner" };

    public ManagedCapitalGuardTests()
    {
        _user.Id.Returns("owner");
        _user.IsAuthenticated.Returns(true);
        _capitals.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(call => _managed);
    }

    [Fact]
    public async Task UpdateCapital_Managed_Fails()
    {
        // Arrange
        var handler = new UpdateCapitalCommandHandler(_capitals, _unitOfWork, _user);

        // Act
        var result = await handler.Handle(new UpdateCapitalCommand(1, "New"), CancellationToken.None);

        // Assert
        AssertManaged(result);
    }

    [Fact]
    public async Task DeleteCapital_Managed_Fails()
    {
        // Arrange
        var handler = new DeleteCapitalCommandHandler(_capitals, _expenses, _incomes, _transfers, _bills, _unitOfWork, _user);

        // Act
        var result = await handler.Handle(new DeleteCapitalCommand(1), CancellationToken.None);

        // Assert
        AssertManaged(result);
        _capitals.DidNotReceive().Delete(Arg.Any<Capital>());
    }

    [Fact]
    public async Task PatchIncludeInTotal_Managed_Fails()
    {
        // Arrange
        var handler = new PatchCapitalIncludeInTotalCommandHandler(_capitals, _user);

        // Act
        var result = await handler.Handle(new PatchCapitalIncludeInTotalCommand(1, false), CancellationToken.None);

        // Assert
        AssertManaged(result);
        await _capitals.DidNotReceive().PatchIncludeInTotalAsync(Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PatchOnlyForSavings_Managed_Fails()
    {
        // Arrange
        var handler = new PatchCapitalSetForSavingsCommandHandler(_capitals, _user);

        // Act
        var result = await handler.Handle(new PatchCapitalSetForSavingsCommand(1, true), CancellationToken.None);

        // Assert
        AssertManaged(result);
        await _capitals.DidNotReceive().PatchSavingsOnlyAsync(Arg.Any<int>(), Arg.Any<bool>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateExpense_Managed_Fails()
    {
        // Arrange
        var handler = new CreateExpenseCommandHandler(_user, _capitals, _expenses, _tags, _unitOfWork);

        // Act
        var result = await handler.Handle(new CreateExpenseCommand(1, 1, 10m, Now, null, []), CancellationToken.None);

        // Assert
        AssertManaged(result);
        _expenses.DidNotReceive().Create(Arg.Any<Expense>());
    }

    [Fact]
    public async Task UpdateExpense_Managed_Fails()
    {
        // Arrange
        _expenses.GetAsync(Arg.Any<ISpecification<Expense>>(), Arg.Any<CancellationToken>())
            .Returns(new Expense(5) { Amount = 10m, PaymentDate = Now, CategoryId = 1, CapitalId = 1, Capital = _managed, Category = new Category(1) { Name = "Food", Type = CategoryType.Expenses } });
        var handler = new UpdateExpenseCommandHandler(_expenses, _capitals, _tags, _unitOfWork, _user);

        // Act
        var result = await handler.Handle(new UpdateExpenseCommand(5, Amount: 20m), CancellationToken.None);

        // Assert
        AssertManaged(result);
        _managed.Balance.Should().Be(100m);
    }

    [Fact]
    public async Task UpdateExpense_MovingToManagedCapital_Fails()
    {
        // Arrange
        _expenses.GetAsync(Arg.Any<ISpecification<Expense>>(), Arg.Any<CancellationToken>())
            .Returns(new Expense(5) { Amount = 10m, PaymentDate = Now, CategoryId = 1, CapitalId = 2, Capital = _regular, Category = new Category(1) { Name = "Food", Type = CategoryType.Expenses } });
        var handler = new UpdateExpenseCommandHandler(_expenses, _capitals, _tags, _unitOfWork, _user);

        // Act
        var result = await handler.Handle(new UpdateExpenseCommand(5, CapitalId: 1), CancellationToken.None);

        // Assert
        AssertManaged(result);
        _regular.Balance.Should().Be(100m);
    }

    [Fact]
    public async Task DeleteExpense_Managed_Fails()
    {
        // Arrange
        _expenses.GetAsync(Arg.Any<ISpecification<Expense>>(), Arg.Any<CancellationToken>())
            .Returns(new Expense(5) { Amount = 10m, PaymentDate = Now, CategoryId = 1, CapitalId = 1, Capital = _managed });
        var handler = new DeleteExpenseCommandHandler(_capitals, _expenses, _unitOfWork, _user);

        // Act
        var result = await handler.Handle(new DeleteExpenseCommand(5), CancellationToken.None);

        // Assert
        AssertManaged(result);
        _expenses.DidNotReceive().Delete(Arg.Any<Expense>());
    }

    [Fact]
    public async Task CreateIncome_Managed_Fails()
    {
        // Arrange
        var handler = new CreateIncomeCommandHandler(_user, _capitals, _incomes, _tags, _unitOfWork);

        // Act
        var result = await handler.Handle(new CreateIncomeCommand(1, 1, 10m, Now, null, []), CancellationToken.None);

        // Assert
        AssertManaged(result);
        _incomes.DidNotReceive().Create(Arg.Any<Income>());
    }

    [Fact]
    public async Task UpdateIncome_Managed_Fails()
    {
        // Arrange
        _incomes.GetAsync(Arg.Any<ISpecification<Income>>(), Arg.Any<CancellationToken>())
            .Returns(new Income(5) { Amount = 10m, PaymentDate = Now, CategoryId = 1, CapitalId = 1, Capital = _managed, Category = new Category(1) { Name = "Salary", Type = CategoryType.Incomes } });
        var handler = new UpdateIncomeCommandHandler(_incomes, _tags, _unitOfWork, _user);

        // Act
        var result = await handler.Handle(new UpdateIncomeCommand(5, Amount: 20m), CancellationToken.None);

        // Assert
        AssertManaged(result);
        _managed.Balance.Should().Be(100m);
    }

    [Fact]
    public async Task DeleteIncome_Managed_Fails()
    {
        // Arrange
        _incomes.GetAsync(Arg.Any<ISpecification<Income>>(), Arg.Any<CancellationToken>())
            .Returns(new Income(5) { Amount = 10m, PaymentDate = Now, CategoryId = 1, CapitalId = 1, Capital = _managed });
        var handler = new DeleteIncomeCommandHandler(_incomes, _capitals, _unitOfWork, _user);

        // Act
        var result = await handler.Handle(new DeleteIncomeCommand(5), CancellationToken.None);

        // Assert
        AssertManaged(result);
        _incomes.DidNotReceive().Delete(Arg.Any<Income>());
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 1)]
    public async Task CreateTransfer_TouchingManaged_Fails(
        int sourceId,
        int destinationId)
    {
        // Arrange
        ReturnCapitalsById();
        var handler = new CreateTransferCommandHandler(_user, _capitals, _transfers, _unitOfWork);

        // Act
        var result = await handler.Handle(new CreateTransferCommand(sourceId, destinationId, 10m, 10m), CancellationToken.None);

        // Assert
        AssertManaged(result);
        _transfers.DidNotReceive().Create(Arg.Any<Transfer>());
    }

    [Fact]
    public async Task DeleteTransfer_TouchingManaged_Fails()
    {
        // Arrange
        ReturnCapitalsById();
        _transfers.GetAsync(Arg.Any<ISpecification<Transfer>>(), Arg.Any<CancellationToken>())
            .Returns(new Transfer { Amount = 10m, DestinationAmount = 10m, SourceCapitalId = 1, DestinationCapitalId = 2 });
        var handler = new DeleteTransferCommandHandler(_transfers, _capitals, _unitOfWork, _user, Substitute.For<IBankNotificationRepository>());

        // Act
        var result = await handler.Handle(new DeleteTransferCommand(3), CancellationToken.None);

        // Assert
        AssertManaged(result);
        _transfers.DidNotReceive().Delete(Arg.Any<Transfer>());
        _managed.Balance.Should().Be(100m);
    }

    [Fact]
    public async Task UpdateTransfer_TouchingManaged_Fails()
    {
        // Arrange
        ReturnCapitalsById();
        _transfers.GetAsync(Arg.Any<ISpecification<Transfer>>(), Arg.Any<CancellationToken>())
            .Returns(new Transfer { Amount = 10m, DestinationAmount = 10m, SourceCapitalId = 1, DestinationCapitalId = 2 });
        var handler = new UpdateTransferCommandHandler(_transfers, _capitals, _unitOfWork, _user);

        // Act
        var result = await handler.Handle(new UpdateTransferCommand(3, 1, 2, 20m, 20m), CancellationToken.None);

        // Assert
        AssertManaged(result);
        _managed.Balance.Should().Be(100m);
        _regular.Balance.Should().Be(100m);
    }

    [Fact]
    public async Task CreateDebt_ReceivedIntoManaged_Fails()
    {
        // Arrange
        var handler = new CreateDebtCommandHandler(_user, _debts, _capitals, _exchange, _unitOfWork);

        // Act
        var result = await handler.Handle(new CreateDebtCommand("Loan", 10m, "UAH", "Bank", "Me", Now, null, null, 1), CancellationToken.None);

        // Assert
        AssertManaged(result);
        _debts.DidNotReceive().Create(Arg.Any<Debt>());
    }

    [Fact]
    public async Task UpdateDebt_PaidFromManaged_Fails()
    {
        // Arrange
        _debts.GetAsync(Arg.Any<ISpecification<Debt>>(), Arg.Any<CancellationToken>())
            .Returns(new Debt(4) { Item = "Loan", Amount = 10m, Currency = CurrencyType.UAH, Source = "Bank", Recipient = "Me", BorrowedAt = Now });
        var handler = new UpdateDebtCommandHandler(_debts, _capitals, _exchange, _unitOfWork, _user);

        // Act
        var result = await handler.Handle(new UpdateDebtCommand(4, IsPaid: true, PayFromCapitalId: 1), CancellationToken.None);

        // Assert
        AssertManaged(result);
        _managed.Balance.Should().Be(100m);
    }

    [Fact]
    public async Task FundGoal_FromManaged_Fails()
    {
        // Arrange
        _goals.GetAsync(Arg.Any<ISpecification<Goal>>(), Arg.Any<CancellationToken>())
            .Returns(new Goal(6) { Title = "Trip", TargetAmount = 1000m, Currency = CurrencyType.UAH });
        var handler = new FundGoalCommandHandler(_goals, _capitals, _unitOfWork, _user);

        // Act
        var result = await handler.Handle(new FundGoalCommand(6, 1, 10m, 10m), CancellationToken.None);

        // Assert
        AssertManaged(result);
        _managed.Balance.Should().Be(100m);
    }

    [Fact]
    public async Task PayUtilityBill_FromManaged_Fails()
    {
        // Arrange
        _bills.GetAsync(Arg.Any<ISpecification<UtilityBill>>(), Arg.Any<CancellationToken>())
            .Returns(new UtilityBill(8) { Name = "Water", EstimatedAmount = 10m, Currency = CurrencyType.UAH, DueDayOfMonth = 5, CapitalId = 1, CategoryId = 1 });
        var handler = new PayUtilityBillCommandHandler(_bills, _capitals, _expenses, _exchange, _unitOfWork, _user);

        // Act
        var result = await handler.Handle(new PayUtilityBillCommand(8, 10m, Now), CancellationToken.None);

        // Assert
        AssertManaged(result);
        _expenses.DidNotReceive().Create(Arg.Any<Expense>());
    }

    private void ReturnCapitalsById()
        => _capitals
            .GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>())
            .Returns(call => ((Deed.Application.Capitals.Specifications.CapitalByIdSpecification)call[0]).Criteria!.Compile()(_managed) ? _managed : _regular);

    private static void AssertManaged(Result result)
    {
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().Contain(DomainErrors.Capital.Managed);
    }
}
