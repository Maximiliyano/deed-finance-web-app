using Deed.Application.Abstractions.Settings;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using Deed.Application.BankNotifications.Import;
using FluentAssertions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Deed.Tests.Unit.BankNotifications;

public sealed class BankOwnTransferImporterTests
{
    private static readonly DateTimeOffset Now = new(2026, 5, 10, 12, 0, 0, TimeSpan.Zero);

    private readonly IBankConnectionRepository _connections = Substitute.For<IBankConnectionRepository>();
    private readonly IBankNotificationRepository _notifications = Substitute.For<IBankNotificationRepository>();
    private readonly ICapitalRepository _capitals = Substitute.For<ICapitalRepository>();
    private readonly ITransferRepository _transfers = Substitute.For<ITransferRepository>();
    private readonly IExpenseRepository _expenses = Substitute.For<IExpenseRepository>();
    private readonly IIncomeRepository _incomes = Substitute.For<IIncomeRepository>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
    private readonly BankOwnTransferImporter _sut;

    private readonly Capital _privat = new(1) { Name = "Privat", Balance = 5000m, Currency = CurrencyType.UAH, IsManaged = true };
    private readonly Capital _mono = new(2) { Name = "Mono", Balance = 100m, Currency = CurrencyType.UAH, IsManaged = true };
    private readonly BankConnection _privatConnection = new(10) { EncryptedToken = "e", AccountIban = "UA1", CapitalId = 1 };
    private readonly BankConnection _monoConnection = new(20) { EncryptedToken = "e", AccountIban = "UA2", CapitalId = 2 };

    public BankOwnTransferImporterTests()
    {
        _clock.UtcNow.Returns(Now);
        _connections.GetAllAsync(Arg.Any<ISpecification<BankConnection>>(), Arg.Any<CancellationToken>())
            .Returns(new List<BankConnection> { _privatConnection, _monoConnection });
        _capitals.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>())
            .Returns(_privat, _mono);
        _notifications.GetAllAsync(Arg.Any<ISpecification<BankNotification>>(), Arg.Any<CancellationToken>())
            .Returns(new List<BankNotification>());

        var settings = Options.Create(new BankPairingSettings { HoldHours = 48, PairWindowHours = 24, RepaymentMaxDays = 365 });

        _sut = new BankOwnTransferImporter(
            _connections,
            _notifications,
            _capitals,
            _transfers,
            new BankCountedRecords(_expenses, _incomes),
            _clock,
            settings);
    }

    [Fact]
    public async Task TryAsync_OwnCardIncomingWithoutTheOtherSide_IsHeldAndNothingIsCounted()
    {
        // Arrange
        var incoming = Notification(BankTransactionDirection.Incoming, "tx-in", _monoConnection.Id);

        // Act
        var result = await _sut.TryAsync(_monoConnection, incoming, true, CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result!.Errors.Should().ContainSingle(e => e.Code == DomainErrors.Bank.WaitingForPair.Code);
        incoming.HeldUntil.Should().Be(Now.AddHours(48));
        incoming.ImportStatus.Should().Be(BankImportStatus.Pending);
        _transfers.DidNotReceive().Create(Arg.Any<Transfer>());
        _mono.Balance.Should().Be(100m);
    }

    [Fact]
    public async Task TryAsync_HoldExpired_StaysPendingAndAsksForTheOtherAccount()
    {
        // Arrange
        var incoming = Notification(BankTransactionDirection.Incoming, "tx-in", _monoConnection.Id);
        incoming.HeldUntil = Now.AddMinutes(-1);

        // Act
        var result = await _sut.TryAsync(_monoConnection, incoming, true, CancellationToken.None);

        // Assert
        result!.Errors.Should().ContainSingle(e => e.Code == DomainErrors.Bank.TransferNeedsAccount.Code);
        incoming.ImportStatus.Should().Be(BankImportStatus.Pending);
        _transfers.DidNotReceive().Create(Arg.Any<Transfer>());
    }

    [Fact]
    public async Task TryAsync_HoldExpiredForANamedPerson_FallsBackToTheNormalImport()
    {
        // Arrange
        var incoming = Notification(BankTransactionDirection.Incoming, "tx-in", _monoConnection.Id);
        incoming.Counterparty = "Іван Петренко";
        incoming.HeldUntil = Now.AddMinutes(-1);

        // Act
        var result = await _sut.TryAsync(_monoConnection, incoming, false, CancellationToken.None);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public async Task TryAsync_AnonymousOutgoingTransferWithoutTheOtherSide_StaysPendingWithoutAHold()
    {
        // Arrange
        var outgoing = Notification(BankTransactionDirection.Outgoing, "tx-out", _privatConnection.Id);
        outgoing.Counterparty = "На свою картку";

        // Act
        var result = await _sut.TryAsync(_privatConnection, outgoing, false, CancellationToken.None);

        // Assert
        result!.Errors.Should().ContainSingle(e => e.Code == DomainErrors.Bank.TransferNeedsAccount.Code);
        outgoing.HeldUntil.Should().BeNull();
        outgoing.ImportStatus.Should().Be(BankImportStatus.Pending);
        _transfers.DidNotReceive().Create(Arg.Any<Transfer>());
        _privat.Balance.Should().Be(5000m);
    }

    [Fact]
    public async Task TryAsync_OutgoingTransferToANamedPerson_ImportsNormally()
    {
        // Arrange
        var outgoing = Notification(BankTransactionDirection.Outgoing, "tx-out", _privatConnection.Id);
        outgoing.Counterparty = "Іван Петренко";

        // Act
        var result = await _sut.TryAsync(_privatConnection, outgoing, false, CancellationToken.None);

        // Assert
        result.Should().BeNull();
        outgoing.HeldUntil.Should().BeNull();
    }

    [Fact]
    public async Task TryAsync_PlainIncomeWithoutOwnSignals_IsNeverHeld()
    {
        // Arrange
        var salary = Notification(BankTransactionDirection.Incoming, "tx-salary", _monoConnection.Id);
        salary.Type = BankTransactionType.TopUp;

        // Act
        var result = await _sut.TryAsync(_monoConnection, salary, false, CancellationToken.None);

        // Assert
        result.Should().BeNull();
        salary.HeldUntil.Should().BeNull();
    }

    [Fact]
    public async Task TryAsync_ImportedPrivatExpenseIsTheOtherSide_CreatesOneTransferAndReplacesTheExpense()
    {
        // Arrange
        var incoming = Notification(BankTransactionDirection.Incoming, "tx-in", _monoConnection.Id);
        var outgoing = Notification(BankTransactionDirection.Outgoing, "tx-out", _privatConnection.Id, BankImportStatus.Imported);
        var expense = new Expense(9) { Amount = 20000m, PaymentDate = Now, CapitalId = 1, CategoryId = 3, BankExternalId = "tx-out", CreatedBy = "owner" };
        _privat.Balance = 5000m;
        _notifications.GetAllAsync(Arg.Any<ISpecification<BankNotification>>(), Arg.Any<CancellationToken>())
            .Returns(new List<BankNotification> { outgoing }, new List<BankNotification>());
        _expenses.GetAllAsync(Arg.Any<ISpecification<Expense>>(), Arg.Any<CancellationToken>()).Returns(new List<Expense> { expense });
        _capitals.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(_privat, _mono);

        // Act
        var result = await _sut.TryAsync(_monoConnection, incoming, true, CancellationToken.None);

        // Assert
        result!.IsSuccess.Should().BeTrue();
        _expenses.Received(1).Delete(expense);
        _transfers.Received(1).Create(Arg.Is<Transfer>(t =>
            t.SourceCapitalId == 1 && t.DestinationCapitalId == 2 && t.Amount == 20000m
            && t.BankExternalId == "tx-out" && t.PairedExternalId == "tx-in" && t.CreatedBy == "owner"));
        _privat.Balance.Should().Be(5000m + 20000m - 20000m);
        _mono.Balance.Should().Be(20100m);
        incoming.ImportStatus.Should().Be(BankImportStatus.Imported);
        outgoing.ImportStatus.Should().Be(BankImportStatus.Imported);
    }

    [Fact]
    public async Task TryAsync_TwoPossibleOtherSides_StaysPendingAndChangesNothing()
    {
        // Arrange
        var incoming = Notification(BankTransactionDirection.Incoming, "tx-in", _monoConnection.Id);
        var first = Notification(BankTransactionDirection.Outgoing, "tx-a", _privatConnection.Id);
        var second = Notification(BankTransactionDirection.Outgoing, "tx-b", _privatConnection.Id);
        _notifications.GetAllAsync(Arg.Any<ISpecification<BankNotification>>(), Arg.Any<CancellationToken>())
            .Returns(new List<BankNotification> { first, second });

        // Act
        var result = await _sut.TryAsync(_monoConnection, incoming, true, CancellationToken.None);

        // Assert
        result!.Errors.Should().ContainSingle(e => e.Code == DomainErrors.Bank.PairAmbiguous.Code);
        _transfers.DidNotReceive().Create(Arg.Any<Transfer>());
        incoming.ImportStatus.Should().Be(BankImportStatus.Pending);
        first.ImportStatus.Should().Be(BankImportStatus.Pending);
        _mono.Balance.Should().Be(100m);
        _privat.Balance.Should().Be(5000m);
    }

    [Fact]
    public async Task TryAsync_SkipAutomation_IsIgnored()
    {
        // Arrange
        var incoming = Notification(BankTransactionDirection.Incoming, "tx-in", _monoConnection.Id);
        incoming.SkipAutomation = true;

        // Act
        var result = await _sut.TryAsync(_monoConnection, incoming, true, CancellationToken.None);

        // Assert
        result.Should().BeNull();
        incoming.HeldUntil.Should().BeNull();
    }

    [Fact]
    public async Task TryAsync_NoOtherConnectionAndAnOwnSignal_StaysPendingWithoutAHold()
    {
        // Arrange
        _connections.GetAllAsync(Arg.Any<ISpecification<BankConnection>>(), Arg.Any<CancellationToken>())
            .Returns(new List<BankConnection> { _monoConnection });
        var incoming = Notification(BankTransactionDirection.Incoming, "tx-in", _monoConnection.Id);

        // Act
        var result = await _sut.TryAsync(_monoConnection, incoming, true, CancellationToken.None);

        // Assert
        result!.Errors.Should().ContainSingle(e => e.Code == DomainErrors.Bank.TransferNeedsAccount.Code);
        incoming.HeldUntil.Should().BeNull();
    }

    [Fact]
    public async Task TryAsync_NoOtherConnectionAndNoOwnSignal_ReturnsNull()
    {
        // Arrange
        _connections.GetAllAsync(Arg.Any<ISpecification<BankConnection>>(), Arg.Any<CancellationToken>())
            .Returns(new List<BankConnection> { _monoConnection });
        var salary = Notification(BankTransactionDirection.Incoming, "tx-salary", _monoConnection.Id);
        salary.Type = BankTransactionType.TopUp;

        // Act
        var result = await _sut.TryAsync(_monoConnection, salary, false, CancellationToken.None);

        // Assert
        result.Should().BeNull();
    }

    private static BankNotification Notification(
        BankTransactionDirection direction,
        string externalId,
        int connectionId,
        BankImportStatus status = BankImportStatus.Pending)
        => new()
        {
            ExternalId = externalId,
            Kind = BankNotificationKind.Transaction,
            Direction = direction,
            Amount = 20000m,
            Currency = "UAH",
            Type = BankTransactionType.Transfer,
            OccurredAt = Now.AddHours(-1),
            BankConnectionId = connectionId,
            ImportStatus = status,
            CreatedBy = "owner"
        };
}
