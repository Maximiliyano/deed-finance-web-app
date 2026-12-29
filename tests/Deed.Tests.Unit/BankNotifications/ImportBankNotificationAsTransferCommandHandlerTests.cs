using Deed.Application.Auth;
using Deed.Application.BankNotifications.Commands.ImportAsTransfer;
using Deed.Application.BankNotifications.Import;
using Deed.Application.BankRules;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.BankNotifications;

public sealed class ImportBankNotificationAsTransferCommandHandlerTests
{
    private readonly IUser _user = Substitute.For<IUser>();
    private readonly IBankNotificationRepository _notifications = Substitute.For<IBankNotificationRepository>();
    private readonly IBankConnectionRepository _connections = Substitute.For<IBankConnectionRepository>();
    private readonly IBankTransferImporter _importer = Substitute.For<IBankTransferImporter>();
    private readonly IBankRuleRepository _rules = Substitute.For<IBankRuleRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly ImportBankNotificationAsTransferCommandHandler _sut;

    private readonly BankConnection _connection = new(7) { EncryptedToken = "enc", AccountIban = "UA1", CapitalId = 1 };
    private readonly BankNotification _notification = Row(10, BankTransactionDirection.Incoming, "Vasylyshyn Maksym");

    public ImportBankNotificationAsTransferCommandHandlerTests()
    {
        _user.Id.Returns("owner");
        _notifications.GetAsync(Arg.Any<ISpecification<BankNotification>>(), Arg.Any<CancellationToken>()).Returns(_notification);
        _connections.GetAsync(Arg.Any<ISpecification<BankConnection>>(), Arg.Any<CancellationToken>()).Returns(_connection);
        _connections.GetAllAsync(Arg.Any<ISpecification<BankConnection>>(), Arg.Any<CancellationToken>()).Returns(new List<BankConnection> { _connection });
        _notifications.GetAllAsync(Arg.Any<ISpecification<BankNotification>>(), Arg.Any<CancellationToken>()).Returns(new List<BankNotification>());
        _rules.GetByUserAsync("owner", Arg.Any<CancellationToken>()).Returns(new List<BankRule>());
        _importer
            .ImportAsync(Arg.Any<BankConnection>(), Arg.Any<BankNotification>(), Arg.Any<int>(), Arg.Any<decimal?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        _sut = new ImportBankNotificationAsTransferCommandHandler(new BankNotificationConverter(_user, _notifications, _connections, Substitute.For<ICategoryRepository>(), new BankRuleManager(_user, _rules, _notifications, _connections), _unitOfWork), _importer);
    }

    [Fact]
    public async Task Handle_PlainRequest_ImportsThatOneRowAndCreatesNoRule()
    {
        // Act
        var result = await _sut.Handle(new ImportBankNotificationAsTransferCommand(10, 2, 150m, false, false), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(1);
        await _importer.Received(1).ImportAsync(_connection, _notification, 2, 150m, Arg.Any<CancellationToken>());
        _rules.DidNotReceive().Create(Arg.Any<BankRule>());
        _notification.IsRead.Should().BeTrue();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RememberRule_SavesARuleFromTheCounterpartyAndDirection()
    {
        // Act
        var result = await _sut.Handle(new ImportBankNotificationAsTransferCommand(10, 2, null, true, false), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _rules.Received(1).Create(Arg.Is<BankRule>(r =>
            r.Counterparty == "Vasylyshyn Maksym" && r.Direction == BankTransactionDirection.Incoming && r.CapitalId == 2));
    }

    [Fact]
    public async Task Handle_RememberRuleThatAlreadyExists_MovesItToTheChosenCapitalWithoutDuplicating()
    {
        // Arrange
        var existing = new BankRule(3) { Counterparty = "VASYLYSHYN MAKSYM", Direction = BankTransactionDirection.Incoming, CapitalId = 5 };
        _rules.GetByUserAsync("owner", Arg.Any<CancellationToken>()).Returns(new List<BankRule> { existing });

        // Act
        await _sut.Handle(new ImportBankNotificationAsTransferCommand(10, 2, null, true, false), CancellationToken.None);

        // Assert
        existing.CapitalId.Should().Be(2);
        _rules.DidNotReceive().Create(Arg.Any<BankRule>());
    }

    [Fact]
    public async Task Handle_RememberRuleWithoutACounterparty_FailsBeforeChangingAnything()
    {
        // Arrange
        _notification.Counterparty = "  ";

        // Act
        var result = await _sut.Handle(new ImportBankNotificationAsTransferCommand(10, 2, null, true, false), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.RuleNeedsCounterparty);
        await _importer.DidNotReceive().ImportAsync(Arg.Any<BankConnection>(), Arg.Any<BankNotification>(), Arg.Any<int>(), Arg.Any<decimal?>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ImportFails_ReturnsTheErrorAndSavesNothing()
    {
        // Arrange
        _importer
            .ImportAsync(Arg.Any<BankConnection>(), Arg.Any<BankNotification>(), Arg.Any<int>(), Arg.Any<decimal?>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure(DomainErrors.Bank.OtherAmountRequired));

        // Act
        var result = await _sut.Handle(new ImportBankNotificationAsTransferCommand(10, 2, null, true, true), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.OtherAmountRequired);
        _rules.DidNotReceive().Create(Arg.Any<BankRule>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ConvertPast_ConvertsOnlyMatchingRowsOfTheSameDirection()
    {
        // Arrange
        var matching = Row(11, BankTransactionDirection.Incoming, "Vasylyshyn Maksym", BankImportStatus.Imported);
        var matchingPending = Row(12, BankTransactionDirection.Incoming, "from VASYLYSHYN MAKSYM", BankImportStatus.Pending);
        var otherDirection = Row(13, BankTransactionDirection.Outgoing, "Vasylyshyn Maksym", BankImportStatus.Imported);
        var otherPerson = Row(14, BankTransactionDirection.Incoming, "John", BankImportStatus.Imported);
        var dismissed = Row(15, BankTransactionDirection.Incoming, "Vasylyshyn Maksym", BankImportStatus.Dismissed);
        _notifications
            .GetAllAsync(Arg.Any<ISpecification<BankNotification>>(), Arg.Any<CancellationToken>())
            .Returns(new List<BankNotification> { _notification, matching, matchingPending, otherDirection, otherPerson, dismissed });

        // Act
        var result = await _sut.Handle(new ImportBankNotificationAsTransferCommand(10, 2, null, true, true), CancellationToken.None);

        // Assert
        result.Value.Should().Be(3);
        await _importer.Received(1).ImportAsync(_connection, matching, 2, null, Arg.Any<CancellationToken>());
        await _importer.Received(1).ImportAsync(_connection, matchingPending, 2, null, Arg.Any<CancellationToken>());
        await _importer.DidNotReceive().ImportAsync(_connection, otherDirection, Arg.Any<int>(), Arg.Any<decimal?>(), Arg.Any<CancellationToken>());
        await _importer.DidNotReceive().ImportAsync(_connection, otherPerson, Arg.Any<int>(), Arg.Any<decimal?>(), Arg.Any<CancellationToken>());
        await _importer.DidNotReceive().ImportAsync(_connection, dismissed, Arg.Any<int>(), Arg.Any<decimal?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ConvertPastRowThatCannotBeConverted_IsSkippedAndNotCounted()
    {
        // Arrange
        var failing = Row(11, BankTransactionDirection.Incoming, "Vasylyshyn Maksym", BankImportStatus.Imported);
        _notifications.GetAllAsync(Arg.Any<ISpecification<BankNotification>>(), Arg.Any<CancellationToken>()).Returns(new List<BankNotification> { failing });
        _importer.ImportAsync(_connection, failing, 2, null, Arg.Any<CancellationToken>()).Returns(Result.Failure(DomainErrors.Bank.NotPending));

        // Act
        var result = await _sut.Handle(new ImportBankNotificationAsTransferCommand(10, 2, null, true, true), CancellationToken.None);

        // Assert
        result.Value.Should().Be(1);
    }

    [Fact]
    public async Task Handle_NotificationOfAnotherUser_IsNotFound()
    {
        // Arrange
        _notifications.GetAsync(Arg.Any<ISpecification<BankNotification>>(), Arg.Any<CancellationToken>()).Returns((BankNotification?)null);

        // Act
        var result = await _sut.Handle(new ImportBankNotificationAsTransferCommand(99, 2, null, false, false), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ExcludedConnection_IsRejected()
    {
        // Arrange
        _connection.IsExcluded = true;

        // Act
        var result = await _sut.Handle(new ImportBankNotificationAsTransferCommand(10, 2, null, false, false), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.NotConnected);
    }

    private static BankNotification Row(
        int id,
        BankTransactionDirection direction,
        string counterparty,
        BankImportStatus status = BankImportStatus.Pending)
        => new(id)
        {
            Kind = BankNotificationKind.Transaction,
            Direction = direction,
            Amount = 100m,
            Currency = "UAH",
            Counterparty = counterparty,
            ExternalId = $"tx-{id}",
            ImportStatus = status,
            BankConnectionId = 7,
            CreatedBy = "owner"
        };
}
