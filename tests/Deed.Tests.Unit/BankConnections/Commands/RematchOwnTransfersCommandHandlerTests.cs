using Deed.Application.Auth;
using Deed.Application.BankConnections.Commands.RematchOwnTransfers;
using Deed.Application.BankConnections.Specifications;
using Deed.Application.BankNotifications.Import;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.BankConnections.Commands;

public sealed class RematchOwnTransfersCommandHandlerTests
{
    private readonly IUser _userMock = Substitute.For<IUser>();
    private readonly IBankConnectionRepository _connectionsMock = Substitute.For<IBankConnectionRepository>();
    private readonly IBankHistoryCapitalImporter _importerMock = Substitute.For<IBankHistoryCapitalImporter>();

    private readonly RematchOwnTransfersCommandHandler _handler;

    public RematchOwnTransfersCommandHandlerTests()
    {
        _userMock.Id.Returns("owner");

        _handler = new RematchOwnTransfersCommandHandler(_userMock, _connectionsMock, _importerMock);
    }

    [Fact]
    public async Task Handle_OnlyActiveLinkedIncludedConnections_AreRematchedAndTheTransfersSummed()
    {
        // Arrange
        var first = new BankConnection(1) { EncryptedToken = "x", AccountIban = "UA1", CapitalId = 10, Status = BankConnectionStatus.Active };
        var second = new BankConnection(2) { EncryptedToken = "x", AccountIban = "UA2", CapitalId = 11, Status = BankConnectionStatus.Active };
        var unlinked = new BankConnection(3) { EncryptedToken = "x", AccountIban = "UA3", CapitalId = null, Status = BankConnectionStatus.Active };
        var excluded = new BankConnection(4) { EncryptedToken = "x", AccountIban = "UA4", CapitalId = 12, Status = BankConnectionStatus.Active, IsExcluded = true };
        var invalid = new BankConnection(5) { EncryptedToken = "x", AccountIban = "UA5", CapitalId = 13, Status = BankConnectionStatus.TokenInvalid };
        _connectionsMock.GetAllAsync(Arg.Any<BankConnectionByUserSpecification>(), Arg.Any<CancellationToken>()).Returns([first, second, unlinked, excluded, invalid]);
        _importerMock.RematchAsync(first, Arg.Any<CancellationToken>()).Returns(new BankHistoryImportResult(0, 2, 0));
        _importerMock.RematchAsync(second, Arg.Any<CancellationToken>()).Returns(new BankHistoryImportResult(0, 1, 0));

        // Act
        var result = await _handler.Handle(new RematchOwnTransfersCommand(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(3);
        await _importerMock.Received(1).RematchAsync(first, Arg.Any<CancellationToken>());
        await _importerMock.Received(1).RematchAsync(second, Arg.Any<CancellationToken>());
        await _importerMock.DidNotReceive().RematchAsync(unlinked, Arg.Any<CancellationToken>());
        await _importerMock.DidNotReceive().RematchAsync(excluded, Arg.Any<CancellationToken>());
        await _importerMock.DidNotReceive().RematchAsync(invalid, Arg.Any<CancellationToken>());
    }
}
