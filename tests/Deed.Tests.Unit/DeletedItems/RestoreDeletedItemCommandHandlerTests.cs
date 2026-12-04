using System.Linq.Expressions;
using Deed.Application.Abstractions.Settings;
using Deed.Application.Auth;
using Deed.Application.DeletedItems;
using Deed.Application.DeletedItems.Commands.Restore;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using FluentAssertions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Deed.Tests.Unit.DeletedItems;

public sealed class RestoreDeletedItemCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private readonly IDeletedItemRepository _repositoryMock = Substitute.For<IDeletedItemRepository>();
    private readonly IUnitOfWork _unitOfWorkMock = Substitute.For<IUnitOfWork>();
    private readonly IDateTimeProvider _clockMock = Substitute.For<IDateTimeProvider>();
    private readonly IUser _userMock = Substitute.For<IUser>();

    private readonly RestoreDeletedItemCommandHandler _handler;

    public RestoreDeletedItemCommandHandlerTests()
    {
        _userMock.Id.Returns("testUser");
        _clockMock.UtcNow.Returns(Now);

        _handler = new RestoreDeletedItemCommandHandler(
            _repositoryMock,
            _unitOfWorkMock,
            _clockMock,
            Options.Create(new SoftDeleteSettings { RetentionMonths = 6, MaxItemsPerKind = 300 }),
            _userMock);
    }

    [Fact]
    public async Task Handle_WhenExpenseRestored_ShouldTakeAmountFromCapitalAndUndelete()
    {
        // Arrange
        var capital = LiveCapital(1, 100);
        var expense = DeletedExpense(5, capital, 30);

        Returns(expense);

        // Act
        var result = await _handler.Handle(new RestoreDeletedItemCommand(DeletedItemKind.Expense, 5), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Restored.Should().Be(1);
        expense.IsDeleted.Should().BeFalse();
        capital.Balance.Should().Be(70);

        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenIncomeRestored_ShouldAddAmountToCapital()
    {
        // Arrange
        var capital = LiveCapital(1, 100);
        var income = new Income(7)
        {
            Amount = 40,
            PaymentDate = Now,
            CategoryId = 2,
            CapitalId = 1,
            Capital = capital,
            Category = new Category(2) { Name = "Salary", Type = CategoryType.Incomes },
            IsDeleted = true,
            DeletedAt = Now.AddDays(-2)
        };

        Returns(income);

        // Act
        var result = await _handler.Handle(new RestoreDeletedItemCommand(DeletedItemKind.Income, 7), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        income.IsDeleted.Should().BeFalse();
        capital.Balance.Should().Be(140);
    }

    [Fact]
    public async Task Handle_WhenCapitalIsDeleted_ShouldBeBlocked()
    {
        // Arrange
        var capital = LiveCapital(1, 100);
        capital.IsDeleted = true;
        var expense = DeletedExpense(5, capital, 30);

        Returns(expense);

        // Act
        var result = await _handler.Handle(new RestoreDeletedItemCommand(DeletedItemKind.Expense, 5), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().ContainSingle(e => e.Code == "DeletedItem.CapitalDeleted");
        expense.IsDeleted.Should().BeTrue();
        capital.Balance.Should().Be(100);

        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenCategoryIsDeleted_ShouldBeBlocked()
    {
        // Arrange
        var capital = LiveCapital(1, 100);
        var expense = DeletedExpense(5, capital, 30);
        expense.Category.IsDeleted = true;

        Returns(expense);

        // Act
        var result = await _handler.Handle(new RestoreDeletedItemCommand(DeletedItemKind.Expense, 5), CancellationToken.None);

        // Assert
        result.Errors.Should().ContainSingle(e => e.Code == "DeletedItem.CategoryDeleted");
        capital.Balance.Should().Be(100);
    }

    [Fact]
    public async Task Handle_WhenCapitalIsManaged_ShouldBeBlocked()
    {
        // Arrange
        var capital = LiveCapital(1, 100);
        capital.IsManaged = true;

        Returns(DeletedExpense(5, capital, 30));

        // Act
        var result = await _handler.Handle(new RestoreDeletedItemCommand(DeletedItemKind.Expense, 5), CancellationToken.None);

        // Assert
        result.Errors.Should().ContainSingle(e => e.Code == "Capital.Managed");
        capital.Balance.Should().Be(100);
    }

    [Fact]
    public async Task Handle_WhenRetentionHasPassed_ShouldReturnNotFound()
    {
        // Arrange
        var capital = LiveCapital(1, 100);
        var expense = DeletedExpense(5, capital, 30);
        expense.DeletedAt = Now.AddMonths(-6).AddMinutes(-1);

        Returns(expense);

        // Act
        var result = await _handler.Handle(new RestoreDeletedItemCommand(DeletedItemKind.Expense, 5), CancellationToken.None);

        // Assert
        result.Errors.Should().ContainSingle(e => e.Code == "DeletedItem.NotFound");
        capital.Balance.Should().Be(100);
    }

    [Fact]
    public async Task Handle_WhenItemIsNotDeleted_ShouldReturnNotFound()
    {
        // Arrange
        var expense = DeletedExpense(5, LiveCapital(1, 100), 30);
        expense.IsDeleted = false;
        expense.DeletedAt = null;

        Returns(expense);

        // Act
        var result = await _handler.Handle(new RestoreDeletedItemCommand(DeletedItemKind.Expense, 5), CancellationToken.None);

        // Assert
        result.Errors.Should().ContainSingle(e => e.Code == "DeletedItem.NotFound");
    }

    [Fact]
    public async Task Handle_WhenItemDoesNotExist_ShouldReturnNotFound()
    {
        // Arrange
        Returns<Goal>(null);

        // Act
        var result = await _handler.Handle(new RestoreDeletedItemCommand(DeletedItemKind.Goal, 9), CancellationToken.None);

        // Assert
        result.Errors.Should().ContainSingle(e => e.Code == "DeletedItem.NotFound");

        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenTransferRestored_ShouldMoveMoneyBetweenBothCapitals()
    {
        // Arrange
        var source = LiveCapital(1, 100);
        var destination = LiveCapital(2, 10);
        var transfer = new Transfer
        {
            Amount = 25,
            DestinationAmount = 20,
            SourceCapitalId = 1,
            SourceCapital = source,
            DestinationCapitalId = 2,
            DestinationCapital = destination,
            IsDeleted = true,
            DeletedAt = Now.AddDays(-1)
        };

        Returns(transfer);

        // Act
        var result = await _handler.Handle(new RestoreDeletedItemCommand(DeletedItemKind.Transfer, 3), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        transfer.IsDeleted.Should().BeFalse();
        source.Balance.Should().Be(75);
        destination.Balance.Should().Be(30);
    }

    [Fact]
    public async Task Handle_WhenDebtCapitalWasDeleted_ShouldUnlinkIt()
    {
        // Arrange
        var capital = LiveCapital(1, 100);
        capital.IsDeleted = true;
        var debt = new Debt(4)
        {
            Item = "Laptop",
            Amount = 500,
            Currency = CurrencyType.USD,
            Source = "Me",
            Recipient = "Friend",
            BorrowedAt = Now,
            CapitalId = 1,
            Capital = capital,
            IsDeleted = true,
            DeletedAt = Now.AddDays(-3)
        };

        Returns(debt);

        // Act
        var result = await _handler.Handle(new RestoreDeletedItemCommand(DeletedItemKind.Debt, 4), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        debt.IsDeleted.Should().BeFalse();
        debt.CapitalId.Should().BeNull();
    }

    [Fact]
    public async Task Handle_WhenCapitalRestored_ShouldBringBackItsRecordsWithoutChangingItsBalance()
    {
        // Arrange
        var deletedAt = Now.AddDays(-10);
        var capital = LiveCapital(1, 500);
        capital.IsDeleted = true;
        capital.DeletedAt = deletedAt;

        var other = LiveCapital(2, 50);
        var expense = DeletedExpense(5, capital, 30);
        expense.DeletedAt = deletedAt;
        var transfer = new Transfer
        {
            Amount = 25,
            DestinationAmount = 20,
            SourceCapitalId = 1,
            SourceCapital = capital,
            DestinationCapitalId = 2,
            DestinationCapital = other,
            IsDeleted = true,
            DeletedAt = deletedAt
        };

        Returns(capital);

        _repositoryMock
            .GetDeletedWithCapitalAsync(1, deletedAt, "testUser", Arg.Any<CancellationToken>())
            .Returns(new CapitalReferences([expense], [], [transfer], [], [], [], []));

        // Act
        var result = await _handler.Handle(new RestoreDeletedItemCommand(DeletedItemKind.Capital, 1), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Restored.Should().Be(3);
        capital.IsDeleted.Should().BeFalse();
        expense.IsDeleted.Should().BeFalse();
        transfer.IsDeleted.Should().BeFalse();
        capital.Balance.Should().Be(500);
        other.Balance.Should().Be(70);

        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenCapitalRestoredAsTransferDestination_ShouldTakeMoneyFromTheOtherCapital()
    {
        // Arrange
        var deletedAt = Now.AddDays(-10);
        var capital = LiveCapital(1, 500);
        capital.IsDeleted = true;
        capital.DeletedAt = deletedAt;

        var other = LiveCapital(2, 50);
        var transfer = new Transfer
        {
            Amount = 25,
            DestinationAmount = 20,
            SourceCapitalId = 2,
            SourceCapital = other,
            DestinationCapitalId = 1,
            DestinationCapital = capital,
            IsDeleted = true,
            DeletedAt = deletedAt
        };

        Returns(capital);

        _repositoryMock
            .GetDeletedWithCapitalAsync(1, deletedAt, "testUser", Arg.Any<CancellationToken>())
            .Returns(new CapitalReferences([], [], [transfer], [], [], [], []));

        // Act
        var result = await _handler.Handle(new RestoreDeletedItemCommand(DeletedItemKind.Capital, 1), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        other.Balance.Should().Be(25);
        capital.Balance.Should().Be(500);
    }

    [Fact]
    public async Task Handle_WhenCapitalRecordsNeedADeletedCategory_ShouldBeBlocked()
    {
        // Arrange
        var deletedAt = Now.AddDays(-10);
        var capital = LiveCapital(1, 500);
        capital.IsDeleted = true;
        capital.DeletedAt = deletedAt;

        var expense = DeletedExpense(5, capital, 30);
        expense.DeletedAt = deletedAt;
        expense.Category.IsDeleted = true;

        Returns(capital);

        _repositoryMock
            .GetDeletedWithCapitalAsync(1, deletedAt, "testUser", Arg.Any<CancellationToken>())
            .Returns(new CapitalReferences([expense], [], [], [], [], [], []));

        // Act
        var result = await _handler.Handle(new RestoreDeletedItemCommand(DeletedItemKind.Capital, 1), CancellationToken.None);

        // Assert
        result.Errors.Should().ContainSingle(e => e.Code == "DeletedItem.CategoryDeleted");
        capital.IsDeleted.Should().BeTrue();
        expense.IsDeleted.Should().BeTrue();

        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private void Returns<TEntity>(TEntity? entity)
        where TEntity : Entity, IAuditableEntity, ISoftDeletableEntity
        => _repositoryMock
            .GetAsync<TEntity>(
                Arg.Any<int>(),
                "testUser",
                Arg.Any<CancellationToken>(),
                Arg.Any<Expression<Func<TEntity, object?>>[]>())
            .Returns(entity);

    private static Capital LiveCapital(
        int id,
        decimal balance)
        => new(id) { Name = $"Capital {id}", Balance = balance, Currency = CurrencyType.UAH };

    private static Expense DeletedExpense(
        int id,
        Capital capital,
        decimal amount)
        => new(id)
        {
            Amount = amount,
            PaymentDate = Now,
            CategoryId = 3,
            CapitalId = capital.Id,
            Capital = capital,
            Category = new Category(3) { Name = "Food", Type = CategoryType.Expenses },
            IsDeleted = true,
            DeletedAt = Now.AddDays(-1)
        };
}
