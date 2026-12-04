using Deed.Application.Auth;
using Deed.Application.BankNotifications.Commands.ImportAsDebt;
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

public sealed class ImportBankNotificationAsDebtCommandHandlerTests
{
    private readonly IUser _user = Substitute.For<IUser>();
    private readonly IBankNotificationRepository _notifications = Substitute.For<IBankNotificationRepository>();
    private readonly IBankConnectionRepository _connections = Substitute.For<IBankConnectionRepository>();
    private readonly IBankDebtImporter _importer = Substitute.For<IBankDebtImporter>();
    private readonly IBankRuleRepository _rules = Substitute.For<IBankRuleRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly ImportBankNotificationAsDebtCommandHandler _sut;

    private readonly BankConnection _connection = new(7) { EncryptedToken = "enc", AccountIban = "UA1", CapitalId = 1 };
    private readonly BankNotification _notification = Row(10, BankTransactionDirection.Outgoing, "Ivan Petrenko");

    public ImportBankNotificationAsDebtCommandHandlerTests()
    {
        _user.Id.Returns("owner");
        _notifications.GetAsync(Arg.Any<ISpecification<BankNotification>>(), Arg.Any<CancellationToken>()).Returns(_notification);
        _connections.GetAsync(Arg.Any<ISpecification<BankConnection>>(), Arg.Any<CancellationToken>()).Returns(_connection);
        _connections.GetAllAsync(Arg.Any<ISpecification<BankConnection>>(), Arg.Any<CancellationToken>()).Returns(new List<BankConnection> { _connection });
        _notifications.GetAllAsync(Arg.Any<ISpecification<BankNotification>>(), Arg.Any<CancellationToken>()).Returns(new List<BankNotification>());
        _rules.GetByUserAsync("owner", Arg.Any<CancellationToken>()).Returns(new List<BankRule>());
        _importer
            .ImportAsync(Arg.Any<BankConnection>(), Arg.Any<BankNotification>(), Arg.Any<CancellationToken>())
            .Returns(Result.Success());

        _sut = new ImportBankNotificationAsDebtCommandHandler(_user, _notifications, _connections, _importer, new BankRuleManager(_user, _rules, _notifications, _connections), _unitOfWork);
    }

    [Fact]
    public async Task Handle_PlainRequest_RecordsThatOneRowAndCreatesNoRule()
    {
        // Act
        var result = await _sut.Handle(new ImportBankNotificationAsDebtCommand(10, false, false), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(1);
        await _importer.Received(1).ImportAsync(_connection, _notification, Arg.Any<CancellationToken>());
        _rules.DidNotReceive().Create(Arg.Any<BankRule>());
        _notification.IsRead.Should().BeTrue();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RememberRule_SavesADebtRuleForThePersonAndDirection()
    {
        // Act
        var result = await _sut.Handle(new ImportBankNotificationAsDebtCommand(10, true, false), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _rules.Received(1).Create(Arg.Is<BankRule>(r =>
            r.Counterparty == "Ivan Petrenko" && r.Direction == BankTransactionDirection.Outgoing
            && r.Action == BankRuleAction.Debt && r.CapitalId == null && r.CategoryId == null));
    }

    [Fact]
    public async Task Handle_RememberRuleThatAlreadyExists_ReplacesItsActionWithoutDuplicating()
    {
        // Arrange
        var existing = new BankRule(3) { Counterparty = "ivan petrenko", Direction = BankTransactionDirection.Outgoing, Action = BankRuleAction.OwnAccount, CapitalId = 5 };
        _rules.GetByUserAsync("owner", Arg.Any<CancellationToken>()).Returns(new List<BankRule> { existing });

        // Act
        await _sut.Handle(new ImportBankNotificationAsDebtCommand(10, true, false), CancellationToken.None);

        // Assert
        existing.Action.Should().Be(BankRuleAction.Debt);
        existing.CapitalId.Should().BeNull();
        _rules.DidNotReceive().Create(Arg.Any<BankRule>());
    }

    [Fact]
    public async Task Handle_RememberRuleWithoutACounterparty_FailsBeforeChangingAnything()
    {
        // Arrange
        _notification.Counterparty = " ";

        // Act
        var result = await _sut.Handle(new ImportBankNotificationAsDebtCommand(10, true, false), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.RuleNeedsCounterparty);
        await _importer.DidNotReceive().ImportAsync(Arg.Any<BankConnection>(), Arg.Any<BankNotification>(), Arg.Any<CancellationToken>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ImportFails_ReturnsTheErrorAndSavesNothing()
    {
        // Arrange
        _importer
            .ImportAsync(Arg.Any<BankConnection>(), Arg.Any<BankNotification>(), Arg.Any<CancellationToken>())
            .Returns(Result.Failure(DomainErrors.Bank.NotConvertible));

        // Act
        var result = await _sut.Handle(new ImportBankNotificationAsDebtCommand(10, true, true), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.NotConvertible);
        _rules.DidNotReceive().Create(Arg.Any<BankRule>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_UnknownNotification_ReturnsNotFound()
    {
        // Arrange
        _notifications.GetAsync(Arg.Any<ISpecification<BankNotification>>(), Arg.Any<CancellationToken>()).Returns((BankNotification?)null);

        // Act
        var result = await _sut.Handle(new ImportBankNotificationAsDebtCommand(99, false, false), CancellationToken.None);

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
        var result = await _sut.Handle(new ImportBankNotificationAsDebtCommand(10, false, false), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.NotConnected);
    }

    [Fact]
    public async Task Handle_ConvertPast_ConvertsOnlyMatchingRowsOfTheSameDirection()
    {
        // Arrange
        var matching = Row(11, BankTransactionDirection.Outgoing, "Ivan Petrenko", BankImportStatus.Imported);
        var matchingPending = Row(12, BankTransactionDirection.Outgoing, "to IVAN PETRENKO", BankImportStatus.Pending);
        var otherDirection = Row(13, BankTransactionDirection.Incoming, "Ivan Petrenko", BankImportStatus.Imported);
        var otherPerson = Row(14, BankTransactionDirection.Outgoing, "Silpo", BankImportStatus.Imported);
        _notifications
            .GetAllAsync(Arg.Any<ISpecification<BankNotification>>(), Arg.Any<CancellationToken>())
            .Returns(new List<BankNotification> { _notification, matching, matchingPending, otherDirection, otherPerson });

        // Act
        var result = await _sut.Handle(new ImportBankNotificationAsDebtCommand(10, true, true), CancellationToken.None);

        // Assert
        result.Value.Should().Be(3);
        await _importer.Received(1).ImportAsync(_connection, matching, Arg.Any<CancellationToken>());
        await _importer.Received(1).ImportAsync(_connection, matchingPending, Arg.Any<CancellationToken>());
        await _importer.DidNotReceive().ImportAsync(_connection, otherDirection, Arg.Any<CancellationToken>());
        await _importer.DidNotReceive().ImportAsync(_connection, otherPerson, Arg.Any<CancellationToken>());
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
