using Deed.Application.Auth;
using Deed.Application.Capitals.Specifications;
using Deed.Application.Incomes.Commands.Create;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.Incomes.Commands;

public sealed class CreateIncomeCommandHandlerTests
{
    private readonly IUser _userMock = Substitute.For<IUser>();
    private readonly ICapitalRepository _capitalRepositoryMock = Substitute.For<ICapitalRepository>();
    private readonly IIncomeRepository _incomeRepositoryMock = Substitute.For<IIncomeRepository>();
    private readonly ITagRepository _tagRepositoryMock = Substitute.For<ITagRepository>();
    private readonly IUnitOfWork _unitOfWorkMock = Substitute.For<IUnitOfWork>();

    private readonly CreateIncomeCommandHandler _handler;

    public CreateIncomeCommandHandlerTests()
    {
        _userMock.IsAuthenticated.Returns(true);
        _handler = new CreateIncomeCommandHandler(_userMock, _capitalRepositoryMock, _incomeRepositoryMock, _tagRepositoryMock, _unitOfWorkMock);
    }

    [Fact]
    public async Task Handle_ShouldReturnId_WhenIncomeCreated()
    {
        // Arrange
        var capital = new Capital(1)
        {
            Name = "TestCapital",
            Balance = 100,
            Currency = CurrencyType.UAH
        };

        var command = new CreateIncomeCommand(capital.Id, 1, 100m, DateTimeOffset.UtcNow, null, []);

        _capitalRepositoryMock.GetAsync(Arg.Any<CapitalByIdSpecification>())
            .Returns(capital);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();

        capital.Balance.Should().Be(200m);

        _capitalRepositoryMock.Received(1).Update(capital);
        _incomeRepositoryMock.Received(1).Create(Arg.Is<Income>(i => i.Amount.Equals(command.Amount)));

        await _capitalRepositoryMock.Received(1).GetAsync(Arg.Any<CapitalByIdSpecification>());
        await _unitOfWorkMock.Received(1).SaveChangesAsync();
    }

    [Fact]
    public async Task Handle_ShouldReturnFailure_WhenCapitalNotFound()
    {
        // Arrange
        var command = new CreateIncomeCommand(1, 1, 100m, DateTimeOffset.UtcNow, null, []);

        _capitalRepositoryMock.GetAsync(Arg.Any<CapitalByIdSpecification>())
            .Returns((Capital?)null);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().OnlyContain(e => e == DomainErrors.General.NotFound("capital"));

        _capitalRepositoryMock.DidNotReceive().Update(Arg.Any<Capital>());
        _incomeRepositoryMock.DidNotReceive().Create(Arg.Any<Income>());

        await _capitalRepositoryMock.Received(1).GetAsync(Arg.Any<CapitalByIdSpecification>());
        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync();
    }

    [Fact]
    public async Task Handle_ShouldCreateTags_WhenTagNamesProvided()
    {
        // Arrange
        var capital = new Capital(1)
        {
            Name = "TestCapital",
            Balance = 500,
            Currency = CurrencyType.USD
        };

        var command = new CreateIncomeCommand(capital.Id, 1, 200m, DateTimeOffset.UtcNow, null, ["salary", "bonus"]);

        Income? createdIncome = null;

        _capitalRepositoryMock.GetAsync(Arg.Any<CapitalByIdSpecification>()).Returns(capital);
        _tagRepositoryMock.GetAllAsync(Arg.Any<ISpecification<Tag>>()).Returns([]);
        _incomeRepositoryMock.When(r => r.Create(Arg.Any<Income>())).Do(ci => createdIncome = ci.Arg<Income>());

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        createdIncome.Should().NotBeNull();
        createdIncome!.Tags.Select(t => t.Tag.Name).Should().BeEquivalentTo("salary", "bonus");
        createdIncome.Tags.Should().OnlyContain(t => t.Income == createdIncome);
    }

    [Fact]
    public async Task Handle_ShouldLinkExistingTagAndCreateOnlyNewOnes_WhenTagAlreadyExists()
    {
        // Arrange
        var capital = new Capital(1)
        {
            Name = "TestCapital",
            Balance = 500,
            Currency = CurrencyType.USD
        };

        var existingTag = new Tag { Name = "salary" };

        var command = new CreateIncomeCommand(capital.Id, 1, 200m, DateTimeOffset.UtcNow, null, ["salary", "bonus"]);

        Income? createdIncome = null;

        _capitalRepositoryMock.GetAsync(Arg.Any<CapitalByIdSpecification>()).Returns(capital);
        _tagRepositoryMock.GetAllAsync(Arg.Any<ISpecification<Tag>>()).Returns([existingTag]);
        _incomeRepositoryMock.When(r => r.Create(Arg.Any<Income>())).Do(ci => createdIncome = ci.Arg<Income>());

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();

        createdIncome.Should().NotBeNull();
        createdIncome!.Tags.Select(t => t.Tag.Name).Should().BeEquivalentTo("salary", "bonus");
        createdIncome.Tags.Should().ContainSingle(t => t.Tag == existingTag);
        createdIncome.Tags.Should().ContainSingle(t => t.Tag != existingTag && t.Tag.Name == "bonus");
    }
}
