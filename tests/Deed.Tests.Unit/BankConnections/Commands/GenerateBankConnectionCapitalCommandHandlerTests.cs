using Deed.Application.BankConnections.Responses;
using Deed.Application.Auth;
using Deed.Application.BankConnections.Commands.GenerateBankConnectionCapital;
using Deed.Application.BankConnections.Service;
using Deed.Domain.Entities;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.BankConnections.Commands;

public sealed class GenerateBankConnectionCapitalCommandHandlerTests
{
    private readonly IUser _user = Substitute.For<IUser>();
    private readonly IBankConnectionRepository _connections = Substitute.For<IBankConnectionRepository>();
    private readonly IBankConnectionCapitalGenerator _generator = Substitute.For<IBankConnectionCapitalGenerator>();
    private readonly GenerateBankConnectionCapitalCommandHandler _handler;

    public GenerateBankConnectionCapitalCommandHandlerTests()
    {
        _user.Id.Returns("owner");

        _handler = new GenerateBankConnectionCapitalCommandHandler(_user, _connections, _generator);
    }

    [Fact]
    public async Task Handle_OwnedConnection_ReturnsGeneratedCapitalId()
    {
        // Arrange
        var connection = new BankConnection(7) { EncryptedToken = "x", AccountIban = "UA1" };
        _connections.GetAsync(Arg.Any<ISpecification<BankConnection>>(), Arg.Any<CancellationToken>()).Returns(connection);
        _generator.GenerateAsync(connection, null, Arg.Any<CancellationToken>()).Returns(Result.Success(new BankCapitalGenerationResponse(42, 0, 0)));

        // Act
        var result = await _handler.Handle(new GenerateBankConnectionCapitalCommand(7), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.CapitalId.Should().Be(42);
    }

    [Fact]
    public async Task Handle_UnknownConnection_ReturnsNotFound()
    {
        // Arrange
        _connections.GetAsync(Arg.Any<ISpecification<BankConnection>>(), Arg.Any<CancellationToken>()).Returns((BankConnection?)null);

        // Act
        var result = await _handler.Handle(new GenerateBankConnectionCapitalCommand(7), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().Contain(DomainErrors.General.NotFound("connection"));
        await _generator.DidNotReceive().GenerateAsync(Arg.Any<BankConnection>(), Arg.Any<decimal?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_GeneratorConflict_ReturnsIt()
    {
        // Arrange
        var connection = new BankConnection(7) { EncryptedToken = "x", AccountIban = "UA1" };
        _connections.GetAsync(Arg.Any<ISpecification<BankConnection>>(), Arg.Any<CancellationToken>()).Returns(connection);
        _generator.GenerateAsync(connection, null, Arg.Any<CancellationToken>()).Returns(Result.Failure<BankCapitalGenerationResponse>(DomainErrors.Bank.CapitalAlreadyGenerated));

        // Act
        var result = await _handler.Handle(new GenerateBankConnectionCapitalCommand(7), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.CapitalAlreadyGenerated);
    }
}
