using Deed.Application.Auth;
using Deed.Application.BankNotifications.Commands.ImportAsRepayment;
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

public sealed class ImportBankNotificationAsRepaymentCommandHandlerTests
{
    private readonly IUser _user = Substitute.For<IUser>();
    private readonly IBankNotificationRepository _notifications = Substitute.For<IBankNotificationRepository>();
    private readonly IBankConnectionRepository _connections = Substitute.For<IBankConnectionRepository>();
    private readonly IDebtRepository _debts = Substitute.For<IDebtRepository>();
    private readonly ICapitalRepository _capitals = Substitute.For<ICapitalRepository>();
    private readonly IExpenseRepository _expenses = Substitute.For<IExpenseRepository>();
    private readonly IIncomeRepository _incomes = Substitute.For<IIncomeRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly ImportBankNotificationAsRepaymentCommandHandler _sut;

    private readonly BankConnection _connection = new(7) { EncryptedToken = "enc", AccountIban = "UA1", CapitalId = 1 };
    private readonly Capital _capital = new(1) { Name = "Mono", Balance = 5000m, Currency = CurrencyType.UAH, IsManaged = true };
    private readonly Debt _debt = new(5)
    {
        Item = "Darynka",
        Amount = 300m,
        Currency = CurrencyType.UAH,
        Source = "Me",
        Recipient = "Darynka",
        BorrowedAt = DateTimeOffset.UtcNow.AddDays(-5),
        Direction = DebtDirection.Lent
    };
    private readonly BankNotification _notification = new()
    {
        ExternalId = "tx-1",
        Kind = BankNotificationKind.Transaction,
        Direction = BankTransactionDirection.Incoming,
        Type = BankTransactionType.TopUp,
        Amount = 100m,
        Currency = "UAH",
        BankConnectionId = 7,
        ImportStatus = BankImportStatus.Pending,
        OccurredAt = DateTimeOffset.UtcNow.AddHours(-1),
        CreatedBy = "owner"
    };

    public ImportBankNotificationAsRepaymentCommandHandlerTests()
    {
        _user.Id.Returns("owner");
        _notifications.GetAsync(Arg.Any<ISpecification<BankNotification>>(), Arg.Any<CancellationToken>()).Returns(_notification);
        _connections.GetAsync(Arg.Any<ISpecification<BankConnection>>(), Arg.Any<CancellationToken>()).Returns(_connection);
        _debts.GetAsync(Arg.Any<ISpecification<Debt>>(), Arg.Any<CancellationToken>()).Returns(_debt);
        _capitals.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(_capital);

        var converter = new BankNotificationConverter(
            _user,
            _notifications,
            _connections,
            Substitute.For<ICategoryRepository>(),
            new BankRuleManager(_user, Substitute.For<IBankRuleRepository>(), _notifications, _connections),
            _unitOfWork);

        _sut = new ImportBankNotificationAsRepaymentCommandHandler(
            _user,
            converter,
            _debts,
            _capitals,
            new BankDebtCloser(new BankCountedRecords(_expenses, _incomes)),
            _unitOfWork);
    }

    [Fact]
    public async Task Handle_PartialPayment_ReducesTheDebtAndImportsTheRow()
    {
        // Arrange
        // Act
        Result result = await _sut.Handle(new ImportBankNotificationAsRepaymentCommand(10, 5), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _debt.RepaidAmount.Should().Be(100m);
        _debt.IsPaid.Should().BeFalse();
        _capital.Balance.Should().Be(5100m);
        _notification.ImportStatus.Should().Be(BankImportStatus.Imported);
        _notification.IsRead.Should().BeTrue();
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_DebtNotFound_ReturnsNotFoundAndSavesNothing()
    {
        // Arrange
        _debts.GetAsync(Arg.Any<ISpecification<Debt>>(), Arg.Any<CancellationToken>()).Returns((Debt?)null);

        // Act
        Result result = await _sut.Handle(new ImportBankNotificationAsRepaymentCommand(10, 5), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeFalse();
        _capital.Balance.Should().Be(5000m);
        _notification.ImportStatus.Should().Be(BankImportStatus.Pending);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_PaymentLargerThanTheRemainder_FailsAndSavesNothing()
    {
        // Arrange
        _notification.Amount = 301m;

        // Act
        Result result = await _sut.Handle(new ImportBankNotificationAsRepaymentCommand(10, 5), CancellationToken.None);

        // Assert
        result.Errors.Should().ContainSingle(e => e.Code == DomainErrors.Debt.RepaymentExceedsRemaining.Code);
        _debt.RepaidAmount.Should().Be(0m);
        _capital.Balance.Should().Be(5000m);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ConnectionWithoutACapital_Fails()
    {
        // Arrange
        _connection.CapitalId = null;

        // Act
        Result result = await _sut.Handle(new ImportBankNotificationAsRepaymentCommand(10, 5), CancellationToken.None);

        // Assert
        result.Errors.Should().ContainSingle(e => e.Code == DomainErrors.Bank.CapitalNotLinked.Code);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }
}
