using Deed.Application.BankNotifications.Import;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.BankNotifications;

public sealed class BankCountedRecordsTests
{
    private readonly IExpenseRepository _expenses = Substitute.For<IExpenseRepository>();
    private readonly IIncomeRepository _incomes = Substitute.For<IIncomeRepository>();
    private readonly BankCountedRecords _sut;

    public BankCountedRecordsTests()
    {
        _sut = new BankCountedRecords(_expenses, _incomes);
    }

    [Fact]
    public void Create_Outgoing_AddsAnExpenseWithTheBankIdAndPurpose()
    {
        // Arrange
        var notification = Notification(BankTransactionDirection.Outgoing, 40m);

        // Act
        _sut.Create(notification, 3, 9);

        // Assert
        _expenses.Received(1).Create(Arg.Is<Expense>(e =>
            e.Amount == 40m && e.CapitalId == 3 && e.CategoryId == 9
            && e.BankExternalId == "tx-1" && e.CreatedBy == "owner" && e.Purpose == "Shop - Milk"));
        _incomes.DidNotReceive().Create(Arg.Any<Income>());
    }

    [Fact]
    public void Create_Incoming_AddsAnIncome()
    {
        // Arrange
        var notification = Notification(BankTransactionDirection.Incoming, 75m);

        // Act
        _sut.Create(notification, 3, 9);

        // Assert
        _incomes.Received(1).Create(Arg.Is<Income>(i => i.Amount == 75m && i.CapitalId == 3 && i.CategoryId == 9 && i.BankExternalId == "tx-1"));
        _expenses.DidNotReceive().Create(Arg.Any<Expense>());
    }

    [Fact]
    public async Task RemoveAsync_Outgoing_DeletesTheExpenseAndGivesTheMoneyBack()
    {
        // Arrange
        var capital = new Capital(3) { Name = "Mono", Balance = 100m, Currency = CurrencyType.UAH };
        var expense = NewExpense(40m);
        _expenses.GetAllAsync(Arg.Any<ISpecification<Expense>>(), Arg.Any<CancellationToken>()).Returns([expense]);

        // Act
        var removed = await _sut.RemoveAsync(Notification(BankTransactionDirection.Outgoing, 40m), capital, CancellationToken.None);

        // Assert
        removed.Should().BeTrue();
        capital.Balance.Should().Be(140m);
        _expenses.Received(1).Delete(expense);
    }

    [Fact]
    public async Task RemoveAsync_Incoming_DeletesTheIncomeAndTakesTheMoneyOut()
    {
        // Arrange
        var capital = new Capital(3) { Name = "Mono", Balance = 100m, Currency = CurrencyType.UAH };
        var income = NewIncome(75m);
        _incomes.GetAllAsync(Arg.Any<ISpecification<Income>>(), Arg.Any<CancellationToken>()).Returns([income]);

        // Act
        var removed = await _sut.RemoveAsync(Notification(BankTransactionDirection.Incoming, 75m), capital, CancellationToken.None);

        // Assert
        removed.Should().BeTrue();
        capital.Balance.Should().Be(25m);
        _incomes.Received(1).Delete(income);
    }

    [Fact]
    public async Task RemoveAsync_WithoutARecord_ChangesNothing()
    {
        // Arrange
        var capital = new Capital(3) { Name = "Mono", Balance = 100m, Currency = CurrencyType.UAH };
        _expenses.GetAllAsync(Arg.Any<ISpecification<Expense>>(), Arg.Any<CancellationToken>()).Returns(new List<Expense>());

        // Act
        var removed = await _sut.RemoveAsync(Notification(BankTransactionDirection.Outgoing, 40m), capital, CancellationToken.None);

        // Assert
        removed.Should().BeFalse();
        capital.Balance.Should().Be(100m);
        _expenses.DidNotReceive().Delete(Arg.Any<Expense>());
    }

    [Fact]
    public async Task CanRemoveAsync_ReflectsWhetherTheRecordExists()
    {
        // Arrange
        _expenses.GetAllAsync(Arg.Any<ISpecification<Expense>>(), Arg.Any<CancellationToken>()).Returns([NewExpense(1m)]);
        _incomes.GetAllAsync(Arg.Any<ISpecification<Income>>(), Arg.Any<CancellationToken>()).Returns(new List<Income>());

        // Act
        var outgoing = await _sut.CanRemoveAsync(Notification(BankTransactionDirection.Outgoing, 1m), 3, CancellationToken.None);
        var incoming = await _sut.CanRemoveAsync(Notification(BankTransactionDirection.Incoming, 1m), 3, CancellationToken.None);

        // Assert
        outgoing.Should().BeTrue();
        incoming.Should().BeFalse();
    }

    [Theory]
    [InlineData(BankTransactionDirection.Outgoing)]
    [InlineData(BankTransactionDirection.Incoming)]
    public async Task ChangeCategoryAsync_ChangesTheCategoryOfTheMatchingRecordOnly(BankTransactionDirection direction)
    {
        // Arrange
        var expense = NewExpense(1m);
        var income = NewIncome(1m);
        _expenses.GetAllAsync(Arg.Any<ISpecification<Expense>>(), Arg.Any<CancellationToken>()).Returns([expense]);
        _incomes.GetAllAsync(Arg.Any<ISpecification<Income>>(), Arg.Any<CancellationToken>()).Returns([income]);

        // Act
        var changed = await _sut.ChangeCategoryAsync(Notification(direction, 1m), 3, 8, CancellationToken.None);

        // Assert
        changed.Should().BeTrue();
        expense.CategoryId.Should().Be(direction == BankTransactionDirection.Outgoing ? 8 : 1);
        income.CategoryId.Should().Be(direction == BankTransactionDirection.Incoming ? 8 : 1);
    }

    [Fact]
    public async Task ChangeCategoryAsync_WithoutARecord_ReturnsFalse()
    {
        // Arrange
        _incomes.GetAllAsync(Arg.Any<ISpecification<Income>>(), Arg.Any<CancellationToken>()).Returns(new List<Income>());

        // Act
        var changed = await _sut.ChangeCategoryAsync(Notification(BankTransactionDirection.Incoming, 1m), 3, 8, CancellationToken.None);

        // Assert
        changed.Should().BeFalse();
    }

    [Fact]
    public async Task GetExternalIdsAsync_MergesExpenseAndIncomeIds()
    {
        // Arrange
        _expenses.GetBankExternalIdsAsync(3, Arg.Any<CancellationToken>()).Returns(Ids("a", "b"));
        _incomes.GetBankExternalIdsAsync(3, Arg.Any<CancellationToken>()).Returns(Ids("b", "c"));

        // Act
        var ids = await _sut.GetExternalIdsAsync(3, CancellationToken.None);

        // Assert
        ids.Should().BeEquivalentTo("a", "b", "c");
    }

    private static HashSet<string> Ids(params string[] ids) => new HashSet<string>(ids);

    private static Expense NewExpense(decimal amount)
        => new() { Amount = amount, CapitalId = 3, CategoryId = 1, PaymentDate = DateTimeOffset.UtcNow };

    private static Income NewIncome(decimal amount)
        => new() { Amount = amount, CapitalId = 3, CategoryId = 1, PaymentDate = DateTimeOffset.UtcNow };

    private static BankNotification Notification(
        BankTransactionDirection direction,
        decimal amount)
        => new()
        {
            ExternalId = "tx-1",
            Direction = direction,
            Amount = amount,
            Currency = "UAH",
            Counterparty = "Shop",
            Purpose = "Milk",
            CreatedBy = "owner"
        };
}
