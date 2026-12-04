using Deed.Application.BankNotifications.Import;
using Deed.Application.BankNotifications.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.BankNotifications;

public sealed class BankHistoryCapitalImporterTests
{
    private static readonly DateTimeOffset Moment = new(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);

    private readonly ICapitalRepository _capitals = Substitute.For<ICapitalRepository>();
    private readonly IBankNotificationRepository _notifications = Substitute.For<IBankNotificationRepository>();
    private readonly IExpenseRepository _expenses = Substitute.For<IExpenseRepository>();
    private readonly IIncomeRepository _incomes = Substitute.For<IIncomeRepository>();
    private readonly ITransferRepository _transfers = Substitute.For<ITransferRepository>();
    private readonly IBankCategorySuggester _suggester = Substitute.For<IBankCategorySuggester>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly BankHistoryCapitalImporter _sut;

    private readonly Capital _capital = new(1) { Name = "Card", Balance = 500m, Currency = CurrencyType.UAH, IsManaged = true, BankConnectionId = 7 };
    private readonly BankConnection _connection = new(7)
    {
        EncryptedToken = "enc",
        AccountIban = "UA1",
        Label = "Card",
        CapitalId = 1,
        CreatedBy = "owner",
        ExpenseCategoryId = 5,
        IncomeCategoryId = 6
    };

    private List<BankNotification> _own = [];

    public BankHistoryCapitalImporterTests()
    {
        _capitals.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(_capital);
        _suggester.SuggestAsync(Arg.Any<BankNotification>(), Arg.Any<CancellationToken>()).Returns((BankCategorySuggestion?)null);

        _notifications
            .GetAllAsync(Arg.Any<BankHistoryImportNotificationsSpecification>(), Arg.Any<CancellationToken>())
            .Returns(_ => _own.Where(n => n.ImportStatus is BankImportStatus.None or BankImportStatus.Pending).ToList());

        _sut = new BankHistoryCapitalImporter(_capitals, _notifications, _expenses, _incomes, _transfers, _suggester, _unitOfWork);
    }

    [Fact]
    public async Task ImportAsync_OutgoingAndIncoming_CreatesRecordsWithoutTouchingTheBalance()
    {
        // Arrange
        var spent = Row(1, BankTransactionDirection.Outgoing, 120m, Moment);
        var earned = Row(2, BankTransactionDirection.Incoming, 300m, Moment.AddHours(1));
        _own = [spent, earned];
        _suggester.SuggestAsync(spent, Arg.Any<CancellationToken>()).Returns(new BankCategorySuggestion(9, "Food"));

        // Act
        var result = await _sut.ImportAsync(_connection, null, true, CancellationToken.None);

        // Assert
        result.Should().Be(new BankHistoryImportResult(2, 0));
        _expenses.Received(1).Create(Arg.Is<Expense>(e =>
            e.CapitalId == 1 && e.Amount == 120m && e.CategoryId == 9 && e.PaymentDate == Moment && e.BankExternalId == "ext-1" && e.CreatedBy == "owner"));
        _incomes.Received(1).Create(Arg.Is<Income>(i =>
            i.CapitalId == 1 && i.Amount == 300m && i.CategoryId == 6 && i.BankExternalId == "ext-2" && i.CreatedBy == "owner"));
        _capital.Balance.Should().Be(500m);
        spent.ImportStatus.Should().Be(BankImportStatus.Imported);
        earned.ImportStatus.Should().Be(BankImportStatus.Imported);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ImportAsync_RowAlreadyRecordedOnTheCapital_IsNotImportedAgain()
    {
        // Arrange
        var recorded = Row(1, BankTransactionDirection.Outgoing, 120m, Moment);
        var deletedIncome = Row(2, BankTransactionDirection.Incoming, 300m, Moment.AddHours(1));
        var fresh = Row(3, BankTransactionDirection.Outgoing, 40m, Moment.AddHours(2));
        _own = [recorded, deletedIncome, fresh];
        IReadOnlySet<string> expenseIds = new HashSet<string> { "ext-1" };
        IReadOnlySet<string> incomeIds = new HashSet<string> { "ext-2" };
        _expenses.GetBankExternalIdsAsync(1, Arg.Any<CancellationToken>()).Returns(expenseIds);
        _incomes.GetBankExternalIdsAsync(1, Arg.Any<CancellationToken>()).Returns(incomeIds);

        // Act
        var result = await _sut.ImportAsync(_connection, null, true, CancellationToken.None);

        // Assert
        result.Imported.Should().Be(1);
        _expenses.Received(1).Create(Arg.Is<Expense>(e => e.BankExternalId == "ext-3"));
        _expenses.DidNotReceive().Create(Arg.Is<Expense>(e => e.BankExternalId == "ext-1"));
        _incomes.DidNotReceive().Create(Arg.Any<Income>());
        recorded.ImportStatus.Should().Be(BankImportStatus.Imported);
        deletedIncome.ImportStatus.Should().Be(BankImportStatus.Imported);
        fresh.ImportStatus.Should().Be(BankImportStatus.Imported);
    }

    [Fact]
    public async Task ImportAsync_NoCategoryResolves_SkipsTheRowAndKeepsItsStatus()
    {
        // Arrange
        _connection.ExpenseCategoryId = null;
        var spent = Row(1, BankTransactionDirection.Outgoing, 120m, Moment);
        var pending = Row(2, BankTransactionDirection.Outgoing, 50m, Moment.AddMinutes(1), BankImportStatus.Pending);
        _own = [spent, pending];

        // Act
        var result = await _sut.ImportAsync(_connection, null, true, CancellationToken.None);

        // Assert
        result.Should().Be(new BankHistoryImportResult(0, 2));
        _expenses.DidNotReceive().Create(Arg.Any<Expense>());
        spent.ImportStatus.Should().Be(BankImportStatus.None);
        pending.ImportStatus.Should().Be(BankImportStatus.Pending);
    }

    [Fact]
    public async Task ImportAsync_CurrencyDiffersFromTheCapital_SkipsTheRow()
    {
        // Arrange
        var foreign = Row(1, BankTransactionDirection.Outgoing, 10m, Moment, currency: "USD");
        _own = [foreign];

        // Act
        var result = await _sut.ImportAsync(_connection, null, true, CancellationToken.None);

        // Assert
        result.Skipped.Should().Be(1);
        _expenses.DidNotReceive().Create(Arg.Any<Expense>());
    }

    [Fact]
    public async Task ImportAsync_UnmanagedCapital_DoesNothing()
    {
        // Arrange
        _capital.IsManaged = false;
        _own = [Row(1, BankTransactionDirection.Outgoing, 10m, Moment)];

        // Act
        var result = await _sut.ImportAsync(_connection, null, true, CancellationToken.None);

        // Assert
        result.Should().Be(BankHistoryImportResult.Empty);
        _expenses.DidNotReceive().Create(Arg.Any<Expense>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ImportAsync_ConnectionWithoutCapital_DoesNothing()
    {
        // Arrange
        _connection.CapitalId = null;

        // Act
        var result = await _sut.ImportAsync(_connection, null, true, CancellationToken.None);

        // Assert
        result.Should().Be(BankHistoryImportResult.Empty);
        await _capitals.DidNotReceive().GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ImportAsync_RunTwice_DoesNotCountTheSameRowsAgain()
    {
        // Arrange
        _own = [Row(1, BankTransactionDirection.Outgoing, 10m, Moment), Row(2, BankTransactionDirection.Incoming, 20m, Moment.AddMinutes(1))];
        _suggester.SuggestAsync(Arg.Any<BankNotification>(), Arg.Any<CancellationToken>()).Returns(new BankCategorySuggestion(9, "Any"));

        // Act
        var first = await _sut.ImportAsync(_connection, null, true, CancellationToken.None);
        var second = await _sut.ImportAsync(_connection, null, true, CancellationToken.None);

        // Assert
        first.Imported.Should().Be(2);
        second.Should().Be(BankHistoryImportResult.Empty);
        _expenses.Received(1).Create(Arg.Any<Expense>());
        _incomes.Received(1).Create(Arg.Any<Income>());
    }

    [Fact]
    public async Task ImportAsync_ManyRows_SavesOncePerBatch()
    {
        // Arrange
        _own = [.. Enumerable.Range(1, 250).Select(i => Row(i, BankTransactionDirection.Outgoing, i, Moment.AddMinutes(i)))];

        // Act
        var result = await _sut.ImportAsync(_connection, null, true, CancellationToken.None);

        // Assert
        result.Imported.Should().Be(250);
        await _unitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Specification_PendingRowsAreOnlyIncludedOnRequest()
    {
        // Arrange
        var pending = Row(1, BankTransactionDirection.Outgoing, 10m, Moment, BankImportStatus.Pending);
        var staged = Row(2, BankTransactionDirection.Outgoing, 10m, Moment);
        var exchange = Row(3, BankTransactionDirection.Outgoing, 10m, Moment);
        exchange.Type = BankTransactionType.Exchange;
        var imported = Row(4, BankTransactionDirection.Outgoing, 10m, Moment, BankImportStatus.Imported);

        // Act
        var withPending = new BankHistoryImportNotificationsSpecification("owner", 7, null, true).Criteria!.Compile();
        var withoutPending = new BankHistoryImportNotificationsSpecification("owner", 7, null, false).Criteria!.Compile();
        var recent = new BankHistoryImportNotificationsSpecification("owner", 7, Moment.AddDays(1), true).Criteria!.Compile();

        // Assert
        withPending(pending).Should().BeTrue();
        withoutPending(pending).Should().BeFalse();
        withoutPending(staged).Should().BeTrue();
        withPending(exchange).Should().BeFalse();
        withPending(imported).Should().BeFalse();
        recent(staged).Should().BeFalse();
    }

    [Fact]
    public async Task ImportAsync_NothingResolvesButTheOtherCategoryExists_UsesIt()
    {
        // Arrange
        _connection.ExpenseCategoryId = null;
        _connection.IncomeCategoryId = null;
        var earned = Row(2, BankTransactionDirection.Incoming, 300m, Moment);
        _own = [earned];
        _suggester.FallbackAsync(earned, Arg.Any<CancellationToken>()).Returns(new BankCategorySuggestion(17, "Other income"));

        // Act
        var result = await _sut.ImportAsync(_connection, null, true, CancellationToken.None);

        // Assert
        result.Imported.Should().Be(1);
        _incomes.Received(1).Create(Arg.Is<Income>(i => i.CategoryId == 17 && i.BankExternalId == "ext-2"));
        earned.ImportStatus.Should().Be(BankImportStatus.Imported);
    }

    [Fact]
    public async Task ImportAsync_ConnectionDefaultCategory_WinsOverTheOtherCategory()
    {
        // Arrange
        var earned = Row(2, BankTransactionDirection.Incoming, 300m, Moment);
        _own = [earned];
        _suggester.FallbackAsync(earned, Arg.Any<CancellationToken>()).Returns(new BankCategorySuggestion(17, "Other income"));

        // Act
        await _sut.ImportAsync(_connection, null, true, CancellationToken.None);

        // Assert
        _incomes.Received(1).Create(Arg.Is<Income>(i => i.CategoryId == 6));
    }

    [Fact]
    public async Task ImportAsync_OtherCategoryDoesNotExist_KeepsTheRowStagedInsteadOfFailing()
    {
        // Arrange
        _connection.ExpenseCategoryId = null;
        _connection.IncomeCategoryId = null;
        var earned = Row(2, BankTransactionDirection.Incoming, 300m, Moment);
        _own = [earned];
        _suggester.FallbackAsync(earned, Arg.Any<CancellationToken>()).Returns((BankCategorySuggestion?)null);

        // Act
        var result = await _sut.ImportAsync(_connection, null, true, CancellationToken.None);

        // Assert
        result.Should().Be(new BankHistoryImportResult(0, 1));
        _incomes.DidNotReceive().Create(Arg.Any<Income>());
        earned.ImportStatus.Should().Be(BankImportStatus.None);
    }

    private static BankNotification Row(
        int id,
        BankTransactionDirection direction,
        decimal amount,
        DateTimeOffset occurredAt,
        BankImportStatus status = BankImportStatus.None,
        int connectionId = 7,
        string currency = "UAH")
        => new(id)
        {
            Kind = BankNotificationKind.Transaction,
            Direction = direction,
            Type = BankTransactionType.Payment,
            ExternalId = $"ext-{id}",
            Amount = amount,
            Currency = currency,
            OccurredAt = occurredAt,
            BankConnectionId = connectionId,
            ImportStatus = status,
            CreatedBy = "owner"
        };
}
