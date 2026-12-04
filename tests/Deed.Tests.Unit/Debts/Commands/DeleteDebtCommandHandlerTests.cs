using Deed.Application.Auth;
using Deed.Application.Debts.Commands.Delete;
using Deed.Application.Debts.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.Debts.Commands;

public sealed class DeleteDebtCommandHandlerTests
{
    private readonly IDebtRepository _repositoryMock = Substitute.For<IDebtRepository>();
    private readonly IBankNotificationRepository _notificationsMock = Substitute.For<IBankNotificationRepository>();
    private readonly IUnitOfWork _unitOfWorkMock = Substitute.For<IUnitOfWork>();
    private readonly IUser _userMock = Substitute.For<IUser>();

    private readonly DeleteDebtCommandHandler _handler;

    public DeleteDebtCommandHandlerTests()
    {
        _userMock.Id.Returns("testuser");
        _handler = new DeleteDebtCommandHandler(_repositoryMock, _notificationsMock, _unitOfWorkMock, _userMock);
    }

    [Fact]
    public async Task Handle_WhenDebtExists_ReturnsSuccess()
    {
        // Arrange
        var debt = new Debt(1)
        {
            Item = "Laptop",
            Amount = 1000m,
            Currency = CurrencyType.USD,
            Source = "John",
            Recipient = "Me",
            BorrowedAt = DateTimeOffset.UtcNow
        };
        var command = new DeleteDebtCommand(1);

        _repositoryMock.GetAsync(Arg.Any<DebtByIdSpecification>()).Returns(debt);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Errors.Should().OnlyContain(c => c.Equals(Error.None));

        _repositoryMock.Received(1).Delete(debt);
        await _repositoryMock.Received(1).GetAsync(Arg.Any<DebtByIdSpecification>());
        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenDebtCameFromABankTransaction_ReopensTheTransactionAndUnlinksTheDebt()
    {
        // Arrange
        var debt = new Debt(1)
        {
            Item = "John",
            Amount = 500m,
            Currency = CurrencyType.UAH,
            Source = "Me",
            Recipient = "John",
            BorrowedAt = DateTimeOffset.UtcNow,
            Direction = DebtDirection.Lent,
            BankExternalId = "tx-1"
        };
        var notification = new BankNotification { ExternalId = "tx-1", ImportStatus = BankImportStatus.Imported, CreatedBy = "testuser" };

        _repositoryMock.GetAsync(Arg.Any<DebtByIdSpecification>()).Returns(debt);
        _notificationsMock.GetAsync(Arg.Any<ISpecification<BankNotification>>(), Arg.Any<CancellationToken>()).Returns(notification);

        // Act
        var result = await _handler.Handle(new DeleteDebtCommand(1), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        notification.ImportStatus.Should().Be(BankImportStatus.Pending);
        debt.BankExternalId.Should().BeNull();
        _repositoryMock.Received(1).Delete(debt);
        await _unitOfWorkMock.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenDebtIsNotFromTheBank_DoesNotTouchNotifications()
    {
        // Arrange
        var debt = new Debt(1) { Item = "Laptop", Amount = 1m, Currency = CurrencyType.USD, Source = "John", Recipient = "Me", BorrowedAt = DateTimeOffset.UtcNow };
        _repositoryMock.GetAsync(Arg.Any<DebtByIdSpecification>()).Returns(debt);

        // Act
        await _handler.Handle(new DeleteDebtCommand(1), CancellationToken.None);

        // Assert
        await _notificationsMock.DidNotReceive().GetAsync(Arg.Any<ISpecification<BankNotification>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenDebtNotFound_ReturnsFailure()
    {
        // Arrange
        var command = new DeleteDebtCommand(99);

        _repositoryMock.GetAsync(Arg.Any<DebtByIdSpecification>()).Returns((Debt?)null);

        // Act
        var result = await _handler.Handle(command, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().OnlyContain(e => e == DomainErrors.General.NotFound("debt"));

        _repositoryMock.Received(0).Delete(Arg.Any<Debt>());
        await _unitOfWorkMock.Received(0).SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
