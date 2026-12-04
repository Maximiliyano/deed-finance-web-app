using Deed.Application.Auth;
using Deed.Application.Capitals.Commands.Update;
using Deed.Application.Capitals.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.Capitals.Commands;

public sealed class UpdateCapitalCommandHandlerTests
{
    private readonly ICapitalRepository _repositoryMock = Substitute.For<ICapitalRepository>();
    private readonly IUnitOfWork _unitOfWorkMock = Substitute.For<IUnitOfWork>();
    private readonly IUser _userMock = Substitute.For<IUser>();

    private readonly UpdateCapitalCommandHandler _handler;

    public UpdateCapitalCommandHandlerTests()
    {
        _userMock.Id.Returns("testUser");
        _handler = new UpdateCapitalCommandHandler(_repositoryMock, _unitOfWorkMock, _userMock);
    }

    [Fact]
    public async Task Handle_GivenNonExistentCapital_ShouldReturnFailure()
    {
        // Arrange
        var command = new UpdateCapitalCommand(1);

        _repositoryMock.GetAsync(Arg.Any<CapitalByIdSpecification>()).Returns((Capital)null);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().OnlyContain(e => e == DomainErrors.General.NotFound("capital"));

        _repositoryMock.DidNotReceive().Update(Arg.Any<Capital>());

        await _repositoryMock.Received(1).GetAsync(Arg.Any<CapitalByIdSpecification>());
        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ShouldReturnSuccess_WhenCapitalHaveNothingToUpdate()
    {
        // Arrange
        const int id = 1;

        var capital = new Capital(id) { Name = "Test", Balance = 100, Currency = CurrencyType.UAH };
        var command = new UpdateCapitalCommand(id);

        _repositoryMock.GetAsync(Arg.Any<CapitalByIdSpecification>()).Returns(capital);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();

        _repositoryMock.DidNotReceive().Update(Arg.Any<Capital>());

        await _repositoryMock.Received(1).GetAsync(Arg.Any<CapitalByIdSpecification>());
        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("New Name", 200.0, CurrencyType.EUR, false)]
    [InlineData("Modified Name", 150.0, null, null)]
    [InlineData("Refreshed Name", null, null, null)]
    [InlineData(null, 150.0, null, null)]
    [InlineData(null, null, CurrencyType.UAH, null)]
    [InlineData(null, null, null, false)]
    [InlineData("Updated Name", null, CurrencyType.USD, null)]
    public async Task Handle_ShouldUpdateCapitalSuccessfully(
        string? name,
        double? balance,
        CurrencyType? currency,
        bool? includeInTotal)
    {
        // Arrange
        const string oldName = "Old Name";
        const decimal oldBalance = 100m;
        const bool oldIncludeInTotal = true;
        const CurrencyType oldCurrency = CurrencyType.USD;

        decimal? currentBalance = balance is null ? null : (decimal)balance;
        var capital = new Capital(1) { Name = oldName, Balance = oldBalance, Currency = oldCurrency, IncludeInTotal = oldIncludeInTotal };
        var command = new UpdateCapitalCommand(
            1,
            name,
            currentBalance,
            currency?.ToString(),
            includeInTotal);

        _repositoryMock.GetAsync(Arg.Any<CapitalByIdSpecification>()).Returns(capital);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();

        capital.Name.Should().Be(name ?? oldName);
        capital.Balance.Should().Be(currentBalance ?? oldBalance);
        capital.Currency.Should().Be(currency ?? oldCurrency);
        capital.IncludeInTotal.Should().Be(includeInTotal ?? oldIncludeInTotal);

        _repositoryMock.Received(1).Update(capital);

        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
