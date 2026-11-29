using Deed.Application.Abstractions.Settings;
using Deed.Application.BankNotifications.Import;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;
using FluentAssertions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Deed.Tests.Unit.BankNotifications;

public sealed class OwnTransferMatcherTests
{
    private static readonly DateTimeOffset At = new(2026, 11, 26, 10, 0, 0, TimeSpan.Zero);

    private readonly ICapitalRepository _capitals = Substitute.For<ICapitalRepository>();
    private readonly IBankNotificationRepository _notifications = Substitute.For<IBankNotificationRepository>();
    private readonly IBankConnectionRepository _connections = Substitute.For<IBankConnectionRepository>();
    private readonly OwnTransferMatcher _sut;
    private readonly Capital _capital = new(1) { Name = "Privat", Balance = 1000m, Currency = CurrencyType.UAH, IsManaged = true, BankConnectionId = 10 };
    private readonly Capital _other = new(2) { Name = "Mono", Balance = 500m, Currency = CurrencyType.UAH, IsManaged = true, BankConnectionId = 20 };

    public OwnTransferMatcherTests()
    {
        _capitals.GetAllAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(new List<Capital> { _other });
        _notifications.GetAllAsync(Arg.Any<ISpecification<BankNotification>>(), Arg.Any<CancellationToken>()).Returns(new List<BankNotification>());
        _connections.GetAllAsync(Arg.Any<ISpecification<BankConnection>>(), Arg.Any<CancellationToken>()).Returns(new List<BankConnection>());

        _sut = new OwnTransferMatcher(_capitals, _notifications, _connections, Options.Create(new OwnTransferSettings()));
    }

    [Fact]
    public async Task FindAsync_OppositeNotificationOnOtherManagedConnection_ReturnsMatch()
    {
        // Arrange
        var outgoing = Notification(BankTransactionDirection.Outgoing, 100m, 10, At);
        var incoming = Notification(BankTransactionDirection.Incoming, 100m, 20, At.AddMinutes(2));
        ReturnCandidates(incoming);

        // Act
        var lookup = await _sut.FindAsync(_capital, outgoing, CancellationToken.None);

        // Assert
        lookup.Match.Should().NotBeNull();
        lookup.Match!.Counterpart.Should().BeSameAs(incoming);
        lookup.Match.CounterpartCapital.Should().BeSameAs(_other);
    }

    [Fact]
    public async Task FindAsync_CounterpartOutsideWindow_ReturnsNoMatch()
    {
        // Arrange
        var outgoing = Notification(BankTransactionDirection.Outgoing, 100m, 10, At);
        ReturnCandidates(Notification(BankTransactionDirection.Incoming, 100m, 20, At.AddMinutes(25)));

        // Act
        var lookup = await _sut.FindAsync(_capital, outgoing, CancellationToken.None);

        // Assert
        lookup.Match.Should().BeNull();
    }

    [Fact]
    public async Task FindAsync_NoOtherManagedCapital_ReturnsNothingAndNeverQueriesNotifications()
    {
        // Arrange
        _capitals.GetAllAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(new List<Capital>());

        // Act
        var lookup = await _sut.FindAsync(_capital, Notification(BankTransactionDirection.Incoming, 30000m, 10, At), CancellationToken.None);

        // Assert
        lookup.Match.Should().BeNull();
        lookup.CounterpartMayArrive.Should().BeFalse();
        await _notifications.DidNotReceive().GetAllAsync(Arg.Any<ISpecification<BankNotification>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FindAsync_UnmanagedCapital_ReturnsNothing()
    {
        // Arrange
        _capital.IsManaged = false;

        // Act
        var lookup = await _sut.FindAsync(_capital, Notification(BankTransactionDirection.Incoming, 100m, 10, At), CancellationToken.None);

        // Assert
        lookup.Match.Should().BeNull();
        await _capitals.DidNotReceive().GetAllAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FindAsync_DifferentCurrencyBothTransfers_ReturnsMatch()
    {
        // Arrange
        _other.Currency = CurrencyType.USD;
        var outgoing = Notification(BankTransactionDirection.Outgoing, 4100m, 10, At, "UAH", BankTransactionType.Transfer);
        var incoming = Notification(BankTransactionDirection.Incoming, 100m, 20, At.AddMinutes(1), "USD", BankTransactionType.Transfer);
        ReturnCandidates(incoming);

        // Act
        var lookup = await _sut.FindAsync(_capital, outgoing, CancellationToken.None);

        // Assert
        lookup.Match.Should().NotBeNull();
    }

    [Fact]
    public async Task FindAsync_CounterpartCurrencyDiffersFromItsCapital_ReturnsNoMatch()
    {
        // Arrange
        var outgoing = Notification(BankTransactionDirection.Outgoing, 100m, 10, At);
        ReturnCandidates(Notification(BankTransactionDirection.Incoming, 100m, 20, At, "UAH"));
        _other.Currency = CurrencyType.EUR;

        // Act
        var lookup = await _sut.FindAsync(_capital, outgoing, CancellationToken.None);

        // Assert
        lookup.Match.Should().BeNull();
    }

    [Fact]
    public async Task FindAsync_NoCounterpartYetButOtherConnectionIsLive_ReportsThatItMayArrive()
    {
        // Arrange
        _connections.GetAllAsync(Arg.Any<ISpecification<BankConnection>>(), Arg.Any<CancellationToken>())
            .Returns(new List<BankConnection> { new(20) { EncryptedToken = "x", AccountIban = "UA2", CapitalId = 2 } });

        // Act
        var lookup = await _sut.FindAsync(_capital, Notification(BankTransactionDirection.Incoming, 30000m, 10, At), CancellationToken.None);

        // Assert
        lookup.Match.Should().BeNull();
        lookup.CounterpartMayArrive.Should().BeTrue();
    }

    private void ReturnCandidates(params BankNotification[] candidates)
        => _notifications
            .GetAllAsync(Arg.Any<ISpecification<BankNotification>>(), Arg.Any<CancellationToken>())
            .Returns(candidates.ToList());

    private static BankNotification Notification(
        BankTransactionDirection direction,
        decimal amount,
        int connectionId,
        DateTimeOffset occurredAt,
        string currency = "UAH",
        BankTransactionType type = BankTransactionType.Payment)
        => new()
        {
            Kind = BankNotificationKind.Transaction,
            Direction = direction,
            Amount = amount,
            Currency = currency,
            Type = type,
            BankConnectionId = connectionId,
            ExternalId = Guid.NewGuid().ToString("N"),
            OccurredAt = occurredAt,
            ImportStatus = BankImportStatus.Pending,
            CreatedBy = "owner"
        };
}
