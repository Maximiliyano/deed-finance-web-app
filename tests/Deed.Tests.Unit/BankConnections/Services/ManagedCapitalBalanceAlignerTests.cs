using Deed.Application.BankConnections.Service;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.BankConnections.Services;

public sealed class ManagedCapitalBalanceAlignerTests
{
    private readonly ICapitalRepository _capitals = Substitute.For<ICapitalRepository>();
    private readonly IBankNotificationRepository _notifications = Substitute.For<IBankNotificationRepository>();
    private readonly ManagedCapitalBalanceAligner _sut;
    private readonly Capital _capital = new(3) { Name = "Mono", Balance = 100m, Currency = CurrencyType.UAH, IsManaged = true, BankConnectionId = 7 };
    private readonly BankConnection _connection = new(7) { EncryptedToken = "x", AccountIban = "UA1", CapitalId = 3, CreatedBy = "owner" };

    public ManagedCapitalBalanceAlignerTests()
    {
        _capitals.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(_capital);
        _notifications.CountAsync(Arg.Any<ISpecification<BankNotification>>(), Arg.Any<CancellationToken>()).Returns(0);

        _sut = new ManagedCapitalBalanceAligner(_capitals, _notifications);
    }

    [Fact]
    public async Task AlignAsync_BalanceDiffers_SetsTheBankBalance()
    {
        // Arrange

        // Act
        var changed = await _sut.AlignAsync(_connection, 250.25m, CancellationToken.None);

        // Assert
        changed.Should().BeTrue();
        _capital.Balance.Should().Be(250.25m);
    }

    [Fact]
    public async Task AlignAsync_BalanceAlreadyEqual_ChangesNothing()
    {
        // Arrange

        // Act
        var changed = await _sut.AlignAsync(_connection, 100m, CancellationToken.None);

        // Assert
        changed.Should().BeFalse();
        await _notifications.DidNotReceive().CountAsync(Arg.Any<ISpecification<BankNotification>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AlignAsync_PendingTransactionsExist_KeepsTheBalanceSoTheyAreNotCountedTwice()
    {
        // Arrange
        _notifications.CountAsync(Arg.Any<ISpecification<BankNotification>>(), Arg.Any<CancellationToken>()).Returns(1);

        // Act
        var changed = await _sut.AlignAsync(_connection, 250m, CancellationToken.None);

        // Assert
        changed.Should().BeFalse();
        _capital.Balance.Should().Be(100m);
    }

    [Fact]
    public async Task AlignAsync_ConnectionWithoutCapital_DoesNothing()
    {
        // Arrange
        _connection.CapitalId = null;

        // Act
        var changed = await _sut.AlignAsync(_connection, 250m, CancellationToken.None);

        // Assert
        changed.Should().BeFalse();
        await _capitals.DidNotReceive().GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AlignAsync_NoManagedCapitalForConnection_DoesNothing()
    {
        // Arrange
        _capitals.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns((Capital?)null);

        // Act
        var changed = await _sut.AlignAsync(_connection, 250m, CancellationToken.None);

        // Assert
        changed.Should().BeFalse();
    }
}
