using Deed.Application.Auth;
using Deed.Application.Transfers.Commands.Delete;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.Transfers.Commands;

public sealed class DeleteBankTransferCommandHandlerTests
{
    private readonly ITransferRepository _transfers = Substitute.For<ITransferRepository>();
    private readonly ICapitalRepository _capitals = Substitute.For<ICapitalRepository>();
    private readonly IBankNotificationRepository _notifications = Substitute.For<IBankNotificationRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly IUser _user = Substitute.For<IUser>();
    private readonly DeleteTransferCommandHandler _sut;

    private readonly Capital _salary = new(2) { Name = "Privat salary", Balance = 0m, Currency = CurrencyType.UAH };
    private readonly Capital _bank = new(1) { Name = "Mono", Balance = 31000m, Currency = CurrencyType.UAH, IsManaged = true };
    private readonly BankNotification _notification = new()
    {
        Kind = BankNotificationKind.Transaction,
        ExternalId = "tx-1",
        ImportStatus = BankImportStatus.Imported,
        CreatedBy = "owner"
    };

    public DeleteBankTransferCommandHandlerTests()
    {
        _user.Id.Returns("owner");
        _notifications.GetAsync(Arg.Any<ISpecification<BankNotification>>(), Arg.Any<CancellationToken>()).Returns(_notification);
        _sut = new DeleteTransferCommandHandler(_transfers, _capitals, _unitOfWork, _user, _notifications);
    }

    [Fact]
    public async Task Handle_BankLinkedTransferIntoAManagedCapital_ReversesOnlyTheManualSideAndReopensTheRow()
    {
        // Arrange
        var transfer = new Transfer { Amount = 30000m, DestinationAmount = 30000m, SourceCapitalId = 2, DestinationCapitalId = 1, BankExternalId = "tx-1" };
        _transfers.GetAsync(Arg.Any<ISpecification<Transfer>>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _capitals.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(_salary, _bank);

        // Act
        var result = await _sut.Handle(new DeleteTransferCommand(5), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _salary.Balance.Should().Be(30000m);
        _bank.Balance.Should().Be(31000m);
        _transfers.Received(1).Delete(transfer);
        _notification.ImportStatus.Should().Be(BankImportStatus.Pending);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_BankLinkedTransferOutOfAManagedCapital_ReversesOnlyTheManualDestination()
    {
        // Arrange
        var transfer = new Transfer { Amount = 400m, DestinationAmount = 400m, SourceCapitalId = 1, DestinationCapitalId = 2, BankExternalId = "tx-1" };
        _salary.Balance = 400m;
        _transfers.GetAsync(Arg.Any<ISpecification<Transfer>>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _capitals.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(_bank, _salary);

        // Act
        var result = await _sut.Handle(new DeleteTransferCommand(5), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _salary.Balance.Should().Be(0m);
        _bank.Balance.Should().Be(31000m);
    }

    [Fact]
    public async Task Handle_ManualTransferTouchingAManagedCapital_IsStillRejected()
    {
        // Arrange
        var transfer = new Transfer { Amount = 10m, DestinationAmount = 10m, SourceCapitalId = 2, DestinationCapitalId = 1 };
        _transfers.GetAsync(Arg.Any<ISpecification<Transfer>>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _capitals.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(_salary, _bank);

        // Act
        var result = await _sut.Handle(new DeleteTransferCommand(5), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Capital.Managed);
        _transfers.DidNotReceive().Delete(Arg.Any<Transfer>());
        _notification.ImportStatus.Should().Be(BankImportStatus.Imported);
    }

    [Fact]
    public async Task Handle_BankLinkedTransferWhoseRowIsGone_StillDeletesTheTransfer()
    {
        // Arrange
        var transfer = new Transfer { Amount = 30000m, DestinationAmount = 30000m, SourceCapitalId = 2, DestinationCapitalId = 1, BankExternalId = "gone" };
        _transfers.GetAsync(Arg.Any<ISpecification<Transfer>>(), Arg.Any<CancellationToken>()).Returns(transfer);
        _capitals.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(_salary, _bank);
        _notifications.GetAsync(Arg.Any<ISpecification<BankNotification>>(), Arg.Any<CancellationToken>()).Returns((BankNotification?)null);

        // Act
        var result = await _sut.Handle(new DeleteTransferCommand(5), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _transfers.Received(1).Delete(transfer);
    }
}
