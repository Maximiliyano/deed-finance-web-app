using Deed.Application.Auth;
using Deed.Application.BankConnections.Commands.DisconnectBankConnection;
using Deed.Application.BankConnections.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.BankConnections.Commands;

public sealed class DisconnectBankConnectionCommandHandlerTests
{
    private readonly IUser _userMock = Substitute.For<IUser>();
    private readonly IBankConnectionRepository _connectionsMock = Substitute.For<IBankConnectionRepository>();
    private readonly IBankAccountRepository _accountsMock = Substitute.For<IBankAccountRepository>();
    private readonly IBankNotificationRepository _notificationsMock = Substitute.For<IBankNotificationRepository>();
    private readonly ICapitalRepository _capitalsMock = Substitute.For<ICapitalRepository>();
    private readonly IUnitOfWork _unitOfWorkMock = Substitute.For<IUnitOfWork>();

    private readonly DisconnectBankConnectionCommandHandler _handler;

    public DisconnectBankConnectionCommandHandlerTests()
    {
        _userMock.Id.Returns("owner");

        _handler = new DisconnectBankConnectionCommandHandler(_userMock, _connectionsMock, _accountsMock, _notificationsMock, _capitalsMock, _unitOfWorkMock);
    }

    [Fact]
    public async Task Handle_Connection_UnlinksItKeepsTheCapitalAndItsFormerLink()
    {
        // Arrange
        var connection = new BankConnection(3) { EncryptedToken = "x", AccountIban = "UA3", Provider = BankProvider.Monobank, Label = "Mono" };
        var managed = new Capital(9) { Name = "Mono", Balance = 5m, Currency = CurrencyType.UAH, IsManaged = true, BankConnectionId = 3 };
        var sourced = new BankAccount(10) { Iban = "UA8", Provider = BankProvider.Monobank, SourceConnectionId = 3 };
        var unrelated = new BankAccount(11) { Iban = "UA9", Provider = BankProvider.Monobank, SourceConnectionId = 4 };
        _connectionsMock.GetAsync(Arg.Any<BankConnectionByIdSpecification>(), Arg.Any<CancellationToken>()).Returns(connection);
        _capitalsMock.GetAllAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(new List<Capital> { managed });
        _accountsMock.GetAllAsync(Arg.Any<BankAccountsByUserSpecification>(), Arg.Any<CancellationToken>()).Returns([sourced, unrelated]);
        _notificationsMock.DeleteByConnectionsAsync("owner", Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>()).Returns(12);

        // Act
        var result = await _handler.Handle(new DisconnectBankConnectionCommand(3), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _connectionsMock.Received(1).Delete(connection);
        managed.IsManaged.Should().BeFalse();
        managed.BankConnectionId.Should().Be(3);
        managed.Balance.Should().Be(5m);
        _accountsMock.Received(1).Delete(sourced);
        _accountsMock.DidNotReceive().Delete(unrelated);
        await _notificationsMock.Received(1).DeleteByConnectionsAsync("owner", Arg.Is<IReadOnlyCollection<int>>(ids => ids.Single() == 3), Arg.Any<CancellationToken>());
        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_UnknownOrForeignConnection_ReturnsNotConnectedAndChangesNothing()
    {
        // Arrange
        _connectionsMock.GetAsync(Arg.Any<BankConnectionByIdSpecification>(), Arg.Any<CancellationToken>()).Returns((BankConnection?)null);

        // Act
        var result = await _handler.Handle(new DisconnectBankConnectionCommand(99), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().Contain(DomainErrors.Bank.NotConnected);
        _connectionsMock.DidNotReceive().Delete(Arg.Any<BankConnection>());
        await _unitOfWorkMock.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _notificationsMock.DidNotReceive().DeleteByConnectionsAsync(Arg.Any<string>(), Arg.Any<IReadOnlyCollection<int>>(), Arg.Any<CancellationToken>());
    }
}
