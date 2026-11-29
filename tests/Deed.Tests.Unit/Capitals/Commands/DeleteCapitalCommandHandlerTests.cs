using Deed.Application.Auth;
using Deed.Application.Capitals.Commands.Delete;
using Deed.Application.Capitals.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.Capitals.Commands;

public sealed class DeleteCapitalCommandHandlerTests
{
    private static readonly CapitalReferenceCounts None = new(0, 0, 0, 0, 0, 0, 0);

    private readonly ICapitalRepository _capitalRepositoryMock = Substitute.For<ICapitalRepository>();
    private readonly IExpenseRepository _expenseRepositoryMock = Substitute.For<IExpenseRepository>();
    private readonly IIncomeRepository _incomeRepositoryMock = Substitute.For<IIncomeRepository>();
    private readonly ITransferRepository _transferRepositoryMock = Substitute.For<ITransferRepository>();
    private readonly IUtilityBillRepository _utilityBillRepositoryMock = Substitute.For<IUtilityBillRepository>();
    private readonly IUnitOfWork _unitOfWorkMock = Substitute.For<IUnitOfWork>();
    private readonly IUser _userMock = Substitute.For<IUser>();

    private readonly DeleteCapitalCommandHandler _handler;

    public DeleteCapitalCommandHandlerTests()
    {
        _userMock.Id.Returns("testUser");
        _capitalRepositoryMock.GetReferenceCountsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(None);
        _handler = new DeleteCapitalCommandHandler(
            _capitalRepositoryMock,
            _expenseRepositoryMock,
            _incomeRepositoryMock,
            _transferRepositoryMock,
            _utilityBillRepositoryMock,
            _unitOfWorkMock,
            _userMock);
    }

    [Fact]
    public async Task Handle_ShouldDeleteCapital_ReturnSuccess()
    {
        // Arrange
        var capital = new Capital(1)
        {
            Name = "Dollars",
            Balance = 100,
            Currency = CurrencyType.USD
        };
        var command = new DeleteCapitalCommand(1);

        _capitalRepositoryMock.GetAsync(Arg.Any<CapitalByIdSpecification>())
            .Returns(capital);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Errors.Should().OnlyContain(c => c.Equals(Error.None));

        _capitalRepositoryMock.Received(1).Delete(capital);

        await _capitalRepositoryMock.Received(1).GetAsync(Arg.Any<CapitalByIdSpecification>());
        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenCapitalHasReferences_ReturnsConflict()
    {
        // Arrange
        var capital = new Capital(1) { Name = "Dollars", Balance = 100, Currency = CurrencyType.USD };

        _capitalRepositoryMock.GetAsync(Arg.Any<CapitalByIdSpecification>()).Returns(capital);
        _capitalRepositoryMock.GetReferenceCountsAsync(1, Arg.Any<CancellationToken>()).Returns(new CapitalReferenceCounts(2, 0, 0, 0, 0, 0, 0));

        // Act
        var result = await _handler.Handle(new DeleteCapitalCommand(1), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().OnlyContain(e => e == DomainErrors.Capital.ReferenceExists);

        _capitalRepositoryMock.DidNotReceive().Delete(Arg.Any<Capital>());
        await _capitalRepositoryMock.DidNotReceive().GetReferencesAsync(Arg.Any<int>(), Arg.Any<CancellationToken>());
        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenDeletingReferences_RemovesRecordsAndUnlinksTheRest()
    {
        // Arrange
        var capital = new Capital(1) { Name = "Cash", Balance = 100, Currency = CurrencyType.UAH };
        var other = new Capital(2) { Name = "Card", Balance = 500, Currency = CurrencyType.UAH };
        var third = new Capital(3) { Name = "Savings", Balance = 900, Currency = CurrencyType.UAH };

        var expense = new Expense { Amount = 10, PaymentDate = DateTimeOffset.UtcNow, CategoryId = 1, CapitalId = 1 };
        var income = new Income { Amount = 20, PaymentDate = DateTimeOffset.UtcNow, CategoryId = 1, CapitalId = 1 };
        var bill = new UtilityBill { Name = "Water", EstimatedAmount = 5, Currency = CurrencyType.UAH, DueDayOfMonth = 5, CapitalId = 1, CategoryId = 1 };
        var outgoing = new Transfer { Amount = 50, DestinationAmount = 40, SourceCapitalId = 1, DestinationCapitalId = 2, SourceCapital = capital, DestinationCapital = other };
        var incoming = new Transfer { Amount = 30, DestinationAmount = 30, SourceCapitalId = 3, DestinationCapitalId = 1, SourceCapital = third, DestinationCapital = capital };
        var debt = new Debt { Item = "Loan", Amount = 5, Currency = CurrencyType.UAH, Source = "a", Recipient = "b", BorrowedAt = DateTimeOffset.UtcNow, CapitalId = 1 };
        var estimation = new BudgetEstimation { Description = "Plan", BudgetAmount = 5, BudgetCurrency = CurrencyType.UAH, CapitalId = 1 };
        var connection = new BankConnection { EncryptedToken = "t", AccountIban = "UA1", CapitalId = 1, AutoImport = true };

        _capitalRepositoryMock.GetAsync(Arg.Any<CapitalByIdSpecification>()).Returns(capital);
        _capitalRepositoryMock.GetReferenceCountsAsync(1, Arg.Any<CancellationToken>()).Returns(new CapitalReferenceCounts(1, 1, 2, 1, 1, 1, 1));
        _capitalRepositoryMock.GetReferencesAsync(1, Arg.Any<CancellationToken>()).Returns(new CapitalReferences(
            [expense], [income], [outgoing, incoming], [bill], [debt], [estimation], [connection]));

        // Act
        var result = await _handler.Handle(new DeleteCapitalCommand(1, true), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();

        other.Balance.Should().Be(460);
        third.Balance.Should().Be(930);

        _expenseRepositoryMock.Received(1).Delete(expense);
        _incomeRepositoryMock.Received(1).Delete(income);
        _utilityBillRepositoryMock.Received(1).Delete(bill);
        _transferRepositoryMock.Received(1).Delete(outgoing);
        _transferRepositoryMock.Received(1).Delete(incoming);
        _capitalRepositoryMock.Received(1).Delete(capital);

        debt.CapitalId.Should().BeNull();
        estimation.CapitalId.Should().BeNull();
        connection.CapitalId.Should().BeNull();
        connection.AutoImport.Should().BeFalse();

        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenATransferTouchesAManagedCapital_ReturnsManagedError()
    {
        // Arrange
        var capital = new Capital(1) { Name = "Cash", Balance = 100, Currency = CurrencyType.UAH };
        var bank = new Capital(2) { Name = "Bank", Balance = 500, Currency = CurrencyType.UAH, IsManaged = true };
        var transfer = new Transfer { Amount = 50, DestinationAmount = 50, SourceCapitalId = 1, DestinationCapitalId = 2, SourceCapital = capital, DestinationCapital = bank };

        _capitalRepositoryMock.GetAsync(Arg.Any<CapitalByIdSpecification>()).Returns(capital);
        _capitalRepositoryMock.GetReferenceCountsAsync(1, Arg.Any<CancellationToken>()).Returns(new CapitalReferenceCounts(0, 0, 1, 0, 0, 0, 0));
        _capitalRepositoryMock.GetReferencesAsync(1, Arg.Any<CancellationToken>()).Returns(new CapitalReferences([], [], [transfer], [], [], [], []));

        // Act
        var result = await _handler.Handle(new DeleteCapitalCommand(1, true), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().OnlyContain(e => e == DomainErrors.Capital.Managed);

        bank.Balance.Should().Be(500);
        _transferRepositoryMock.DidNotReceive().Delete(Arg.Any<Transfer>());
        _capitalRepositoryMock.DidNotReceive().Delete(Arg.Any<Capital>());
        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenCapitalIsManaged_ReturnsManagedError()
    {
        // Arrange
        var capital = new Capital(1) { Name = "Bank", Balance = 100, Currency = CurrencyType.UAH, IsManaged = true };

        _capitalRepositoryMock.GetAsync(Arg.Any<CapitalByIdSpecification>()).Returns(capital);

        // Act
        var result = await _handler.Handle(new DeleteCapitalCommand(1, true), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().OnlyContain(e => e == DomainErrors.Capital.Managed);

        _capitalRepositoryMock.DidNotReceive().Delete(Arg.Any<Capital>());
    }

    [Fact]
    public async Task Handle_ShouldDeleteNotFoundCapital_ReturnFailure()
    {
        // Arrange
        var command = new DeleteCapitalCommand(1);

        _capitalRepositoryMock.GetAsync(Arg.Any<CapitalByIdSpecification>())
            .Returns((Capital)null);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().OnlyContain(x => x == DomainErrors.General.NotFound("capital"));

        _capitalRepositoryMock.Received(0).Delete(Arg.Any<Capital>());

        await _capitalRepositoryMock.Received(1).GetAsync(Arg.Any<CapitalByIdSpecification>());
        await _unitOfWorkMock.Received(0).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
};
