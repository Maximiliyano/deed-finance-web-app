using Deed.Application.Auth;
using Deed.Application.Expenses.Commands.Update;
using Deed.Application.Expenses.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.Expenses.Commands;

public sealed class UpdateManagedExpenseCommandHandlerTests
{
    private static readonly DateTimeOffset Paid = new(2026, 11, 20, 14, 35, 12, TimeSpan.Zero);

    private readonly IExpenseRepository _expenses = Substitute.For<IExpenseRepository>();
    private readonly ICapitalRepository _capitals = Substitute.For<ICapitalRepository>();
    private readonly ITagRepository _tags = Substitute.For<ITagRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IUser _user = Substitute.For<IUser>();
    private readonly UpdateExpenseCommandHandler _handler;
    private readonly Expense _expense;

    public UpdateManagedExpenseCommandHandlerTests()
    {
        _user.Id.Returns("owner");
        _tags.GetAllAsync(Arg.Any<ISpecification<Tag>>(), Arg.Any<CancellationToken>()).Returns(Enumerable.Empty<Tag>());

        _expense = new Expense(1)
        {
            Amount = 150m,
            PaymentDate = Paid,
            CategoryId = 1,
            Category = new Category(1) { Name = "Food", Type = CategoryType.Expenses },
            CapitalId = 1,
            Capital = new Capital(1) { Name = "Mono", Balance = 850m, Currency = CurrencyType.UAH, IsManaged = true },
            Purpose = "Silpo"
        };

        _expenses.GetAsync(Arg.Any<ExpenseByIdSpecification>()).Returns(_expense);
        _handler = new UpdateExpenseCommandHandler(_expenses, _capitals, _tags, _unitOfWork, _user);
    }

    [Fact]
    public async Task Handle_ManagedCapital_NoteCategoryAndTagsAreSavedWithoutTouchingTheBalance()
    {
        // Arrange
        var command = new UpdateExpenseCommand(1, CategoryId: 7, Purpose: "Weekly shopping", TagNames: ["home"]);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _expense.CategoryId.Should().Be(7);
        _expense.Purpose.Should().Be("Weekly shopping");
        _expense.Tags.Should().ContainSingle().Which.Tag.Name.Should().Be("home");
        _expense.Amount.Should().Be(150m);
        _expense.Capital!.Balance.Should().Be(850m);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ManagedCapital_SameAmountAndCapitalWithADifferentDate_KeepsTheBankTimestamp()
    {
        // Arrange
        var command = new UpdateExpenseCommand(1, CategoryId: 1, CapitalId: 1, Amount: 150m, Purpose: "Silpo", Date: Paid.Date);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _expense.PaymentDate.Should().Be(Paid);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ManagedCapital_ChangedAmount_IsRejectedAndNothingChanges()
    {
        // Arrange
        var command = new UpdateExpenseCommand(1, Amount: 99m, Purpose: "Edited");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Capital.Managed);
        _expense.Amount.Should().Be(150m);
        _expense.Purpose.Should().Be("Silpo");
        _expense.Capital!.Balance.Should().Be(850m);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ManagedCapital_MovingToAnotherCapital_IsRejected()
    {
        // Arrange
        var command = new UpdateExpenseCommand(1, CapitalId: 2);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Capital.Managed);
        _expense.CapitalId.Should().Be(1);
        await _capitals.DidNotReceive().GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>());
    }
}
