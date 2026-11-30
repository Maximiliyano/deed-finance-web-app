using Deed.Application.Abstractions.Settings;
using Deed.Application.BankNotifications.Import;
using Deed.Application.BankNotifications.Specifications;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;
using FluentAssertions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Deed.Tests.Unit.BankNotifications;

public sealed class BankHistoryCapitalImporterTests
{
    private static readonly DateTimeOffset Moment = new(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);

    private readonly ICapitalRepository _capitals = Substitute.For<ICapitalRepository>();
    private readonly IBankNotificationRepository _notifications = Substitute.For<IBankNotificationRepository>();
    private readonly IBankConnectionRepository _connections = Substitute.For<IBankConnectionRepository>();
    private readonly IExpenseRepository _expenses = Substitute.For<IExpenseRepository>();
    private readonly IIncomeRepository _incomes = Substitute.For<IIncomeRepository>();
    private readonly ITransferRepository _transfers = Substitute.For<ITransferRepository>();
    private readonly IBankCategorySuggester _suggester = Substitute.For<IBankCategorySuggester>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly BankHistoryCapitalImporter _sut;

    private readonly Capital _capital = new(1) { Name = "Card", Balance = 500m, Currency = CurrencyType.UAH, IsManaged = true, BankConnectionId = 7 };
    private readonly Capital _other = new(2) { Name = "Mono", Balance = 700m, Currency = CurrencyType.UAH, IsManaged = true, BankConnectionId = 8 };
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
    private List<BankNotification> _candidates = [];

    public BankHistoryCapitalImporterTests()
    {
        _capitals.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(_capital);
        _capitals.GetAllAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(new List<Capital>());
        _connections.GetAllAsync(Arg.Any<ISpecification<BankConnection>>(), Arg.Any<CancellationToken>()).Returns(new List<BankConnection>());
        _expenses.GetAllAsync(Arg.Any<ISpecification<Expense>>(), Arg.Any<CancellationToken>()).Returns(new List<Expense>());
        _incomes.GetAllAsync(Arg.Any<ISpecification<Income>>(), Arg.Any<CancellationToken>()).Returns(new List<Income>());
        _suggester.SuggestAsync(Arg.Any<BankNotification>(), Arg.Any<CancellationToken>()).Returns((BankCategorySuggestion?)null);

        _notifications
            .GetAllAsync(Arg.Any<BankHistoryImportNotificationsSpecification>(), Arg.Any<CancellationToken>())
            .Returns(_ => _own.Where(n => n.ImportStatus is BankImportStatus.None or BankImportStatus.Pending).ToList());

        _notifications
            .GetAllAsync(Arg.Any<HistoryTransferCandidatesSpecification>(), Arg.Any<CancellationToken>())
            .Returns(_ => _candidates);

        _sut = new BankHistoryCapitalImporter(
            _capitals, _notifications, _connections, _expenses, _incomes, _transfers, _suggester, _unitOfWork, Options.Create(new OwnTransferSettings()));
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
        result.Should().Be(new BankHistoryImportResult(2, 0, 0));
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
        result.Should().Be(new BankHistoryImportResult(0, 0, 2));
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
    public async Task ImportAsync_CounterpartImportedEarlierAsExpense_ReplacesItWithOneTransfer()
    {
        // Arrange
        var incoming = Row(1, BankTransactionDirection.Incoming, 1000m, Moment);
        var outgoing = Row(50, BankTransactionDirection.Outgoing, 1000m, Moment.AddMinutes(-2), BankImportStatus.Imported, connectionId: 8);
        var expense = new Expense { Amount = 1000m, PaymentDate = outgoing.OccurredAt, CategoryId = 5, CapitalId = 2, BankExternalId = "ext-50" };
        _own = [incoming];
        _candidates = [outgoing];
        ReturnOtherCapital();
        _expenses.GetAllAsync(Arg.Any<ISpecification<Expense>>(), Arg.Any<CancellationToken>()).Returns(new List<Expense> { expense });

        // Act
        var result = await _sut.ImportAsync(_connection, null, true, CancellationToken.None);

        // Assert
        result.Should().Be(new BankHistoryImportResult(0, 1, 0));
        _transfers.Received(1).Create(Arg.Is<Transfer>(t =>
            t.SourceCapitalId == 2 && t.DestinationCapitalId == 1 && t.Amount == 1000m && t.DestinationAmount == 1000m && t.CreatedBy == "owner"));
        _expenses.Received(1).Delete(expense);
        _incomes.DidNotReceive().Create(Arg.Any<Income>());
        _capital.Balance.Should().Be(500m);
        _other.Balance.Should().Be(700m);
        incoming.ImportStatus.Should().Be(BankImportStatus.Imported);
        outgoing.ImportStatus.Should().Be(BankImportStatus.Imported);
    }

    [Fact]
    public async Task ImportAsync_OutgoingMatchesIncomeCountedOnTheOtherCapital_RemovesTheIncome()
    {
        // Arrange
        var outgoing = Row(1, BankTransactionDirection.Outgoing, 40m, Moment);
        var incoming = Row(60, BankTransactionDirection.Incoming, 40m, Moment.AddMinutes(1), BankImportStatus.Imported, connectionId: 8);
        var income = new Income { Amount = 40m, PaymentDate = incoming.OccurredAt, CategoryId = 6, CapitalId = 2, BankExternalId = "ext-60" };
        _own = [outgoing];
        _candidates = [incoming];
        ReturnOtherCapital();
        _incomes.GetAllAsync(Arg.Any<ISpecification<Income>>(), Arg.Any<CancellationToken>()).Returns(new List<Income> { income });

        // Act
        var result = await _sut.ImportAsync(_connection, null, true, CancellationToken.None);

        // Assert
        result.Transfers.Should().Be(1);
        _transfers.Received(1).Create(Arg.Is<Transfer>(t => t.SourceCapitalId == 1 && t.DestinationCapitalId == 2));
        _incomes.Received(1).Delete(income);
        _expenses.DidNotReceive().Create(Arg.Any<Expense>());
    }

    [Fact]
    public async Task ImportAsync_CounterpartStillPending_PairsWithoutDeletingAnything()
    {
        // Arrange
        var incoming = Row(1, BankTransactionDirection.Incoming, 250m, Moment);
        var outgoing = Row(50, BankTransactionDirection.Outgoing, 250m, Moment.AddMinutes(-1), BankImportStatus.Pending, connectionId: 8);
        _own = [incoming];
        _candidates = [outgoing];
        ReturnOtherCapital();

        // Act
        var result = await _sut.ImportAsync(_connection, null, true, CancellationToken.None);

        // Assert
        result.Transfers.Should().Be(1);
        _expenses.DidNotReceive().Delete(Arg.Any<Expense>());
        outgoing.ImportStatus.Should().Be(BankImportStatus.Imported);
    }

    [Fact]
    public async Task ImportAsync_NoOtherManagedCapital_ImportsTheRowNormally()
    {
        // Arrange
        var incoming = Row(1, BankTransactionDirection.Incoming, 1000m, Moment);
        _own = [incoming];
        _candidates = [Row(50, BankTransactionDirection.Outgoing, 1000m, Moment.AddMinutes(-2), BankImportStatus.Imported, connectionId: 8)];

        // Act
        var result = await _sut.ImportAsync(_connection, null, true, CancellationToken.None);

        // Assert
        result.Should().Be(new BankHistoryImportResult(1, 0, 0));
        _transfers.DidNotReceive().Create(Arg.Any<Transfer>());
        _incomes.Received(1).Create(Arg.Any<Income>());
        await _notifications.DidNotReceive().GetAllAsync(Arg.Any<HistoryTransferCandidatesSpecification>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ImportAsync_OtherConnectionIsNotLive_ImportsTheRowNormally()
    {
        // Arrange
        _own = [Row(1, BankTransactionDirection.Incoming, 1000m, Moment)];
        _candidates = [Row(50, BankTransactionDirection.Outgoing, 1000m, Moment.AddMinutes(-2), BankImportStatus.Pending, connectionId: 8)];
        _capitals.GetAllAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(new List<Capital> { _other });

        // Act
        var result = await _sut.ImportAsync(_connection, null, true, CancellationToken.None);

        // Assert
        result.Should().Be(new BankHistoryImportResult(1, 0, 0));
        _transfers.DidNotReceive().Create(Arg.Any<Transfer>());
    }

    [Fact]
    public async Task ImportAsync_ImportedCounterpartWithoutStoredRecord_ImportsTheRowNormally()
    {
        // Arrange
        _own = [Row(1, BankTransactionDirection.Incoming, 1000m, Moment)];
        _candidates = [Row(50, BankTransactionDirection.Outgoing, 1000m, Moment.AddMinutes(-2), BankImportStatus.Imported, connectionId: 8)];
        ReturnOtherCapital();

        // Act
        var result = await _sut.ImportAsync(_connection, null, true, CancellationToken.None);

        // Assert
        result.Should().Be(new BankHistoryImportResult(1, 0, 0));
        _transfers.DidNotReceive().Create(Arg.Any<Transfer>());
    }

    [Fact]
    public async Task ImportAsync_CounterpartOutsideTheWindow_ImportsTheRowNormally()
    {
        // Arrange
        _own = [Row(1, BankTransactionDirection.Incoming, 1000m, Moment)];
        _candidates = [Row(50, BankTransactionDirection.Outgoing, 1000m, Moment.AddHours(-1), BankImportStatus.Pending, connectionId: 8)];
        ReturnOtherCapital();

        // Act
        var result = await _sut.ImportAsync(_connection, null, true, CancellationToken.None);

        // Assert
        result.Should().Be(new BankHistoryImportResult(1, 0, 0));
    }

    [Fact]
    public async Task ImportAsync_CounterpartHasDifferentAmount_ImportsTheRowNormally()
    {
        // Arrange
        _own = [Row(1, BankTransactionDirection.Incoming, 1000m, Moment)];
        _candidates = [Row(50, BankTransactionDirection.Outgoing, 999m, Moment, BankImportStatus.Pending, connectionId: 8)];
        ReturnOtherCapital();

        // Act
        var result = await _sut.ImportAsync(_connection, null, true, CancellationToken.None);

        // Assert
        result.Should().Be(new BankHistoryImportResult(1, 0, 0));
    }

    [Fact]
    public async Task ImportAsync_TwoRowsOneCounterpart_PairsOnlyTheClosest()
    {
        // Arrange
        var near = Row(1, BankTransactionDirection.Incoming, 100m, Moment);
        var far = Row(2, BankTransactionDirection.Incoming, 100m, Moment.AddMinutes(5));
        _own = [near, far];
        _candidates = [Row(50, BankTransactionDirection.Outgoing, 100m, Moment.AddMinutes(1), BankImportStatus.Pending, connectionId: 8)];
        ReturnOtherCapital();

        // Act
        var result = await _sut.ImportAsync(_connection, null, true, CancellationToken.None);

        // Assert
        result.Should().Be(new BankHistoryImportResult(1, 1, 0));
        _transfers.Received(1).Create(Arg.Any<Transfer>());
        _incomes.Received(1).Create(Arg.Is<Income>(i => i.BankExternalId == "ext-2"));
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
        result.Should().Be(new BankHistoryImportResult(0, 0, 1));
        _incomes.DidNotReceive().Create(Arg.Any<Income>());
        earned.ImportStatus.Should().Be(BankImportStatus.None);
    }

    [Fact]
    public async Task RematchAsync_IdenticalTransactionOfAnotherUser_LabelsOnlyTheOwnRecord()
    {
        // Arrange
        var outgoing = Row(1, BankTransactionDirection.Outgoing, 1000m, Moment, BankImportStatus.Imported);
        var expense = new Expense { Amount = 1000m, PaymentDate = outgoing.OccurredAt, CategoryId = 5, CapitalId = 1, BankExternalId = "ext-1", Purpose = "To Ivan" };
        var theirs = Row(70, BankTransactionDirection.Incoming, 1000m, Moment.AddMinutes(2), BankImportStatus.Imported, connectionId: 99);
        _notifications.GetAllAsync(Arg.Any<ImportedBankNotificationsSpecification>(), Arg.Any<CancellationToken>()).Returns(new List<BankNotification> { outgoing });
        _expenses.GetAllAsync(Arg.Any<ISpecification<Expense>>(), Arg.Any<CancellationToken>()).Returns(new List<Expense> { expense });
        ReturnOtherUsers(new CrossUserCandidate(theirs, "bob@example.com"));

        // Act
        var result = await _sut.RematchAsync(_connection, CancellationToken.None);

        // Assert
        result.Should().Be(new BankHistoryImportResult(0, 0, 0, 1));
        expense.Purpose.Should().Be("To Ivan · Deed user bo***@example.com");
        _transfers.DidNotReceive().Create(Arg.Any<Transfer>());
        _expenses.DidNotReceive().Delete(Arg.Any<Expense>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RematchAsync_RecordAlreadyLabelled_IsNotLabelledAgain()
    {
        // Arrange
        var outgoing = Row(1, BankTransactionDirection.Outgoing, 1000m, Moment, BankImportStatus.Imported);
        var expense = new Expense { Amount = 1000m, PaymentDate = outgoing.OccurredAt, CategoryId = 5, CapitalId = 1, BankExternalId = "ext-1", Purpose = "Deed user bo***@example.com" };
        _notifications.GetAllAsync(Arg.Any<ImportedBankNotificationsSpecification>(), Arg.Any<CancellationToken>()).Returns(new List<BankNotification> { outgoing });
        _expenses.GetAllAsync(Arg.Any<ISpecification<Expense>>(), Arg.Any<CancellationToken>()).Returns(new List<Expense> { expense });
        ReturnOtherUsers(new CrossUserCandidate(Row(70, BankTransactionDirection.Incoming, 1000m, Moment, BankImportStatus.Imported, connectionId: 99), "bob@example.com"));

        // Act
        var result = await _sut.RematchAsync(_connection, CancellationToken.None);

        // Assert
        result.Should().Be(BankHistoryImportResult.Empty);
        expense.Purpose.Should().Be("Deed user bo***@example.com");
        await _notifications.DidNotReceive().GetCrossUserCandidatesAsync(Arg.Any<string>(), Arg.Any<IReadOnlyCollection<decimal>>(), Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RematchAsync_OtherUserTransactionInAnotherCurrencyOrSameDirection_IsNotLinked()
    {
        // Arrange
        var outgoing = Row(1, BankTransactionDirection.Outgoing, 1000m, Moment, BankImportStatus.Imported);
        var expense = new Expense { Amount = 1000m, PaymentDate = outgoing.OccurredAt, CategoryId = 5, CapitalId = 1, BankExternalId = "ext-1" };
        _notifications.GetAllAsync(Arg.Any<ImportedBankNotificationsSpecification>(), Arg.Any<CancellationToken>()).Returns(new List<BankNotification> { outgoing });
        _expenses.GetAllAsync(Arg.Any<ISpecification<Expense>>(), Arg.Any<CancellationToken>()).Returns(new List<Expense> { expense });
        ReturnOtherUsers(
            new CrossUserCandidate(Row(70, BankTransactionDirection.Incoming, 1000m, Moment, BankImportStatus.Imported, connectionId: 99, currency: "USD"), "usd@example.com"),
            new CrossUserCandidate(Row(71, BankTransactionDirection.Outgoing, 1000m, Moment, BankImportStatus.Imported, connectionId: 99), "same@example.com"));

        // Act
        var result = await _sut.RematchAsync(_connection, CancellationToken.None);

        // Assert
        result.Should().Be(BankHistoryImportResult.Empty);
        expense.Purpose.Should().BeNull();
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RematchAsync_ExpenseAndIncomeOnDifferentCards_BecomeOneTransfer()
    {
        // Arrange
        var outgoing = Row(1, BankTransactionDirection.Outgoing, 1000m, Moment, BankImportStatus.Imported);
        var incoming = Row(60, BankTransactionDirection.Incoming, 1000m, Moment.AddMinutes(1), BankImportStatus.Imported, connectionId: 8);
        var expense = new Expense { Amount = 1000m, PaymentDate = outgoing.OccurredAt, CategoryId = 5, CapitalId = 1, BankExternalId = "ext-1" };
        var income = new Income { Amount = 1000m, PaymentDate = incoming.OccurredAt, CategoryId = 6, CapitalId = 2, BankExternalId = "ext-60" };
        _notifications.GetAllAsync(Arg.Any<ImportedBankNotificationsSpecification>(), Arg.Any<CancellationToken>()).Returns(new List<BankNotification> { outgoing });
        _candidates = [incoming];
        ReturnOtherCapital();
        _expenses.GetAllAsync(Arg.Any<ISpecification<Expense>>(), Arg.Any<CancellationToken>()).Returns(new List<Expense> { expense });
        _incomes.GetAllAsync(Arg.Any<ISpecification<Income>>(), Arg.Any<CancellationToken>()).Returns(new List<Income> { income });

        // Act
        var result = await _sut.RematchAsync(_connection, CancellationToken.None);

        // Assert
        result.Should().Be(new BankHistoryImportResult(0, 1, 0));
        _transfers.Received(1).Create(Arg.Is<Transfer>(t =>
            t.SourceCapitalId == 1 && t.DestinationCapitalId == 2 && t.Amount == 1000m && t.DestinationAmount == 1000m && t.CreatedBy == "owner"));
        _expenses.Received(1).Delete(expense);
        _incomes.Received(1).Delete(income);
        _capital.Balance.Should().Be(500m);
        _other.Balance.Should().Be(700m);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RematchAsync_NoOppositeRowOnAnotherCard_ChangesNothing()
    {
        // Arrange
        var outgoing = Row(1, BankTransactionDirection.Outgoing, 1000m, Moment, BankImportStatus.Imported);
        var expense = new Expense { Amount = 1000m, PaymentDate = outgoing.OccurredAt, CategoryId = 5, CapitalId = 1, BankExternalId = "ext-1" };
        _notifications.GetAllAsync(Arg.Any<ImportedBankNotificationsSpecification>(), Arg.Any<CancellationToken>()).Returns(new List<BankNotification> { outgoing });
        _candidates = [];
        ReturnOtherCapital();
        _expenses.GetAllAsync(Arg.Any<ISpecification<Expense>>(), Arg.Any<CancellationToken>()).Returns(new List<Expense> { expense });

        // Act
        var result = await _sut.RematchAsync(_connection, CancellationToken.None);

        // Assert
        result.Should().Be(BankHistoryImportResult.Empty);
        _transfers.DidNotReceive().Create(Arg.Any<Transfer>());
        _expenses.DidNotReceive().Delete(Arg.Any<Expense>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RematchAsync_RowWhoseRecordIsGone_IsIgnoredWithoutLookingForCounterparts()
    {
        // Arrange
        var outgoing = Row(1, BankTransactionDirection.Outgoing, 1000m, Moment, BankImportStatus.Imported);
        _notifications.GetAllAsync(Arg.Any<ImportedBankNotificationsSpecification>(), Arg.Any<CancellationToken>()).Returns(new List<BankNotification> { outgoing });

        // Act
        var result = await _sut.RematchAsync(_connection, CancellationToken.None);

        // Assert
        result.Should().Be(BankHistoryImportResult.Empty);
        await _notifications.DidNotReceive().GetAllAsync(Arg.Any<HistoryTransferCandidatesSpecification>(), Arg.Any<CancellationToken>());
        _transfers.DidNotReceive().Create(Arg.Any<Transfer>());
    }

    [Fact]
    public async Task RematchAsync_CapitalIsNotManaged_ReturnsEmptyWithoutReadingNotifications()
    {
        // Arrange
        _capital.IsManaged = false;

        // Act
        var result = await _sut.RematchAsync(_connection, CancellationToken.None);

        // Assert
        result.Should().Be(BankHistoryImportResult.Empty);
        await _notifications.DidNotReceive().GetAllAsync(Arg.Any<ImportedBankNotificationsSpecification>(), Arg.Any<CancellationToken>());
    }

    private void ReturnOtherUsers(params CrossUserCandidate[] candidates)
        => _notifications
            .GetCrossUserCandidatesAsync(Arg.Any<string>(), Arg.Any<IReadOnlyCollection<decimal>>(), Arg.Any<DateTimeOffset>(), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns(candidates);

    private void ReturnOtherCapital()
    {
        _capitals.GetAllAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(new List<Capital> { _other });
        _connections
            .GetAllAsync(Arg.Any<ISpecification<BankConnection>>(), Arg.Any<CancellationToken>())
            .Returns(new List<BankConnection> { new(8) { EncryptedToken = "enc", AccountIban = "UA2", CapitalId = 2 } });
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
