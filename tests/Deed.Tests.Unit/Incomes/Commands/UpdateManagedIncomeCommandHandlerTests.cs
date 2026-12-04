using Deed.Application.Auth;
using Deed.Application.Incomes.Commands.Update;
using Deed.Application.Incomes.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.Incomes.Commands;

public sealed class UpdateManagedIncomeCommandHandlerTests
{
    private static readonly DateTimeOffset Paid = new(2026, 11, 20, 14, 35, 12, TimeSpan.Zero);

    private readonly IIncomeRepository _incomes = Substitute.For<IIncomeRepository>();
    private readonly ITagRepository _tags = Substitute.For<ITagRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IUser _user = Substitute.For<IUser>();
    private readonly UpdateIncomeCommandHandler _handler;
    private readonly Income _income;

    public UpdateManagedIncomeCommandHandlerTests()
    {
        _user.Id.Returns("owner");
        _tags.GetAllAsync(Arg.Any<ISpecification<Tag>>(), Arg.Any<CancellationToken>()).Returns(Enumerable.Empty<Tag>());

        _income = new Income(1)
        {
            Amount = 200m,
            PaymentDate = Paid,
            CategoryId = 1,
            Category = new Category(1) { Name = "Other income", Type = CategoryType.Incomes },
            CapitalId = 1,
            Capital = new Capital(1) { Name = "Mono", Balance = 1200m, Currency = CurrencyType.UAH, IsManaged = true },
            Purpose = "John"
        };

        _incomes.GetAsync(Arg.Any<IncomeByIdSpecification>()).Returns(_income);
        _handler = new UpdateIncomeCommandHandler(_incomes, _tags, _unitOfWork, _user);
    }

    [Fact]
    public async Task Handle_ManagedCapital_NoteCategoryAndTagsAreSavedWithoutTouchingTheBalance()
    {
        // Arrange
        var command = new UpdateIncomeCommand(1, CategoryId: 9, Purpose: "Birthday gift", TagNames: ["family"]);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _income.CategoryId.Should().Be(9);
        _income.Purpose.Should().Be("Birthday gift");
        _income.Tags.Should().ContainSingle().Which.Tag.Name.Should().Be("family");
        _income.Amount.Should().Be(200m);
        _income.Capital!.Balance.Should().Be(1200m);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ManagedCapital_ADifferentDateIsIgnoredAndKeepsTheBankTimestamp()
    {
        // Arrange
        var command = new UpdateIncomeCommand(1, Amount: 200m, Purpose: "Gift", PaymentDate: Paid.Date);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _income.PaymentDate.Should().Be(Paid);
        _income.Purpose.Should().Be("Gift");
    }

    [Fact]
    public async Task Handle_ManagedCapital_ChangedAmount_IsRejectedAndNothingChanges()
    {
        // Arrange
        var command = new UpdateIncomeCommand(1, Amount: 500m, Purpose: "Edited");

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Capital.Managed);
        _income.Amount.Should().Be(200m);
        _income.Purpose.Should().Be("John");
        _income.Capital!.Balance.Should().Be(1200m);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
