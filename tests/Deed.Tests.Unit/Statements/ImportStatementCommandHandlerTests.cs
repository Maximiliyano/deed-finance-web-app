using Deed.Application.Auth;
using Deed.Application.Statements;
using Deed.Application.Statements.Commands.Import;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.Statements;

public sealed class ImportStatementCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);
    private static readonly byte[] File = [1, 2, 3];

    private readonly IUser _user = Substitute.For<IUser>();
    private readonly ICapitalRepository _capitals = Substitute.For<ICapitalRepository>();
    private readonly IExpenseRepository _expenses = Substitute.For<IExpenseRepository>();
    private readonly IIncomeRepository _incomes = Substitute.For<IIncomeRepository>();
    private readonly ICategoryRepository _categories = Substitute.For<ICategoryRepository>();
    private readonly IStatementParser _parser = Substitute.For<IStatementParser>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly ImportStatementCommandHandler _sut;

    private readonly Capital _existing = new(1) { Name = "Privat salary", Balance = 1000m, Currency = CurrencyType.UAH };
    private readonly StatementRow _salary = new(new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero), "*1234", "Salary", 30000m, "UAH", 31000m, "Зарплата");
    private readonly StatementRow _shop = new(new DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.Zero), "*1234", "Silpo", -150m, "UAH", 30850m, "Супермаркети");
    private readonly StatementRow _dollars = new(new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero), "*9999", "Amazon", -10m, "USD", 90m, null, -10m, "USD");

    public ImportStatementCommandHandlerTests()
    {
        _user.Id.Returns("owner");
        _clock.UtcNow.Returns(Now);
        _capitals.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(_existing);
        _capitals.AnyAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(false);
        _expenses.GetBankExternalIdsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(new HashSet<string>());
        _incomes.GetBankExternalIdsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(new HashSet<string>());
        _expenses.GetAllAsync(Arg.Any<ISpecification<Expense>>(), Arg.Any<CancellationToken>()).Returns(new List<Expense>());
        _incomes.GetAllAsync(Arg.Any<ISpecification<Income>>(), Arg.Any<CancellationToken>()).Returns(new List<Income>());
        ReturnCategories(new Category(10) { Name = "Зарплата", Type = CategoryType.Incomes }, new Category(11) { Name = "Other income", Type = CategoryType.Incomes },
            new Category(20) { Name = "Супермаркети", Type = CategoryType.Expenses }, new Category(21) { Name = "Other", Type = CategoryType.Expenses });
        ReturnStatement(_salary, _shop, _dollars);

        _sut = new ImportStatementCommandHandler(_user, _capitals, _expenses, _incomes, _categories, _parser, _clock, _unitOfWork);
    }

    [Fact]
    public async Task Handle_DryRunWithoutTargets_ListsEveryCardWithItsRowsAndChangesNothing()
    {
        // Act
        var result = await _sut.Handle(Command(), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Cards.Select(c => c.Card).Should().Equal("*1234", "*9999");
        result.Value.Cards[0].Rows.Select(r => (r.Description, r.Status)).Should().Equal(("Salary", "New"), ("Silpo", "New"));
        result.Value.Cards[0].Currency.Should().Be("UAH");
        result.Value.Cards[0].ClosingBalance.Should().Be(30850m);
        result.Value.Cards[0].CapitalId.Should().BeNull();
        result.Value.Cards[1].ClosingBalance.Should().Be(90m);
        _expenses.DidNotReceive().Create(Arg.Any<Expense>());
        _capitals.DidNotReceive().Create(Arg.Any<Capital>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_DryRunWithAnExistingCapital_FlagsKnownRowsAndPossibleManualDuplicates()
    {
        // Arrange
        var ids = StatementRowIds.Create([_salary, _shop, _dollars]);
        _incomes.GetBankExternalIdsAsync(1, Arg.Any<CancellationToken>()).Returns(new HashSet<string> { ids[0] });
        _expenses
            .GetAllAsync(Arg.Any<ISpecification<Expense>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Expense> { new(9) { Amount = 150m, PaymentDate = _shop.Date.AddDays(1), CapitalId = 1, CategoryId = 3 } });

        // Act
        var result = await _sut.Handle(Command(Existing("*1234", 1)), CancellationToken.None);

        // Assert
        var card = result.Value.Cards[0];
        card.CapitalId.Should().Be(1);
        card.CapitalName.Should().Be("Privat salary");
        card.CapitalBalance.Should().Be(1000m);
        card.CapitalCreated.Should().BeFalse();
        card.Rows.Select(r => r.Status).Should().Equal("Duplicate", "PossibleDuplicate");
    }

    [Fact]
    public async Task Handle_DryRunWithANewCapital_ShowsItAsToBeCreatedWithoutCreatingIt()
    {
        // Act
        var result = await _sut.Handle(Command(New("*9999", " Amazon card ")), CancellationToken.None);

        // Assert
        var card = result.Value.Cards[1];
        card.CapitalCreated.Should().BeTrue();
        card.CapitalName.Should().Be("Amazon card");
        card.CapitalId.Should().BeNull();
        _capitals.DidNotReceive().Create(Arg.Any<Capital>());
    }

    [Fact]
    public async Task Handle_RowsOfAnotherCurrencyOrInTheFutureOrOutgoingFromSavings_AreBlocked()
    {
        // Arrange
        _existing.OnlyForSavings = true;
        ReturnStatement(
            _salary with { Currency = "USD" },
            _salary with { Date = Now.AddDays(1), Description = "Tomorrow" },
            _shop,
            _salary with { Date = Now, Description = "Today" });

        // Act
        var result = await _sut.Handle(Command(Existing("*1234", 1)), CancellationToken.None);

        // Assert
        result.Value.Cards[0].Rows.Select(r => r.Status).Should().Equal("CurrencyMismatch", "FutureDate", "SavingsOnly", "New");
    }

    [Fact]
    public async Task Handle_ImportIntoAnExistingCapital_CreatesRowsWithNameMatchedCategoriesAndLeavesTheBalance()
    {
        // Arrange
        var ids = StatementRowIds.Create([_salary, _shop, _dollars]);
        ReturnStatement(_salary, _shop with { Category = "Unknown bank category", OriginalAmount = -5m, OriginalCurrency = "USD" });

        // Act
        var result = await _sut.Handle(Command(true, Existing("*1234", 1)), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Imported.Should().Be(2);
        _incomes.Received(1).Create(Arg.Is<Income>(i => i.Amount == 30000m && i.CategoryId == 10 && i.CapitalId == 1 && i.Capital == null && i.Purpose == "Salary"));
        _expenses.Received(1).Create(Arg.Is<Expense>(e => e.Amount == 150m && e.CategoryId == 21 && e.CapitalId == 1 && e.Purpose == "Silpo (5 USD)"));
        _existing.Balance.Should().Be(1000m);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        ids.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Handle_ImportWithANewCapital_CreatesTheCapitalAndLinksTheRowsToIt()
    {
        // Arrange
        Capital? created = null;
        _capitals.When(c => c.Create(Arg.Any<Capital>())).Do(call => created = call.Arg<Capital>());

        // Act
        var result = await _sut.Handle(Command(true, New("*9999", "Amazon card", StatementBalanceMode.SetClosing)), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        created.Should().NotBeNull();
        created!.Name.Should().Be("Amazon card");
        created.Currency.Should().Be(CurrencyType.USD);
        created.IncludeInTotal.Should().BeTrue();
        created.Balance.Should().Be(90m);
        _expenses.Received(1).Create(Arg.Is<Expense>(e => e.Amount == 10m && e.Capital == created && e.CapitalId == 0 && e.CategoryId == 21));
        result.Value.Cards[1].CapitalCreated.Should().BeTrue();
        result.Value.Cards[1].BalanceChange.Should().Be(90m);
        _existing.Balance.Should().Be(1000m);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_OneImportCanUpdateOneCardAndCreateAnother()
    {
        // Arrange
        Capital? created = null;
        _capitals.When(c => c.Create(Arg.Any<Capital>())).Do(call => created = call.Arg<Capital>());

        // Act
        var result = await _sut.Handle(
            Command(true, Existing("*1234", 1, StatementBalanceMode.Apply), New("*9999", "Dollar card", StatementBalanceMode.Apply)),
            CancellationToken.None);

        // Assert
        result.Value.Imported.Should().Be(3);
        _existing.Balance.Should().Be(30850m);
        created!.Balance.Should().Be(-10m);
        result.Value.Cards.Select(c => c.Imported).Should().Equal(2, 1);
    }

    [Fact]
    public async Task Handle_CardWithoutATarget_IsSkippedByTheImport()
    {
        // Act
        var result = await _sut.Handle(Command(true, Existing("*1234", 1)), CancellationToken.None);

        // Assert
        result.Value.Cards[1].Imported.Should().Be(0);
        _expenses.DidNotReceive().Create(Arg.Is<Expense>(e => e.Amount == 10m));
    }

    [Fact]
    public async Task Handle_SetClosingWithoutAClosingBalance_FailsAndChangesNothing()
    {
        // Arrange
        ReturnStatement(_salary with { Balance = null });

        // Act
        var result = await _sut.Handle(Command(true, Existing("*1234", 1, StatementBalanceMode.SetClosing)), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Statement.ClosingBalanceMissing);
        _incomes.DidNotReceive().Create(Arg.Any<Income>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_IncludeIds_ImportsOnlyThoseRowsIncludingATickedPossibleDuplicate()
    {
        // Arrange
        var ids = StatementRowIds.Create([_salary, _shop, _dollars]);
        _expenses
            .GetAllAsync(Arg.Any<ISpecification<Expense>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Expense> { new(9) { Amount = 150m, PaymentDate = _shop.Date, CapitalId = 1, CategoryId = 3 } });

        // Act
        var result = await _sut.Handle(Command(true, [ids[1]], Existing("*1234", 1)), CancellationToken.None);

        // Assert
        result.Value.Imported.Should().Be(1);
        _expenses.Received(1).Create(Arg.Is<Expense>(e => e.BankExternalId == ids[1]));
        _incomes.DidNotReceive().Create(Arg.Any<Income>());
    }

    [Fact]
    public async Task Handle_PossibleDuplicateNotTicked_IsNotImportedWhenNoIdsAreGiven()
    {
        // Arrange
        _expenses
            .GetAllAsync(Arg.Any<ISpecification<Expense>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Expense> { new(9) { Amount = 150m, PaymentDate = _shop.Date, CapitalId = 1, CategoryId = 3 } });

        // Act
        var result = await _sut.Handle(Command(true, Existing("*1234", 1)), CancellationToken.None);

        // Assert
        result.Value.Imported.Should().Be(1);
        _expenses.DidNotReceive().Create(Arg.Any<Expense>());
    }

    [Fact]
    public async Task Handle_NoCategoryForARowWithoutANameMatch_FailsAndChangesNothing()
    {
        // Arrange
        ReturnStatement(_shop with { Category = null });

        // Act
        var result = await _sut.Handle(Command(true, (string[]?)null, Existing("*1234", 1)) with { ExpenseCategoryId = null }, CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.CategoryRequired);
        _expenses.DidNotReceive().Create(Arg.Any<Expense>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_DefaultCategoryOfTheWrongTypeOrUnknown_IsRejected()
    {
        // Arrange
        ReturnStatement(_shop with { Category = null });

        // Act
        var wrongType = await _sut.Handle(Command(true, (string[]?)null, Existing("*1234", 1)) with { ExpenseCategoryId = 10 }, CancellationToken.None);

        // Assert
        wrongType.Errors.Should().Contain(DomainErrors.Bank.CategoryTypeMismatch);

        // Arrange
        _categories.GetAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>()).Returns((Category?)null);

        // Act
        var unknown = await _sut.Handle(Command(true, (string[]?)null, Existing("*1234", 1)) with { ExpenseCategoryId = 99 }, CancellationToken.None);

        // Assert
        unknown.Errors.Should().Contain(DomainErrors.General.NotFound("category"));
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_NewCapitalNameAlreadyUsed_IsRejectedAndNothingIsCreated()
    {
        // Arrange
        _capitals.AnyAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(true);

        // Act
        var result = await _sut.Handle(Command(true, New("*1234", "Taken")), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(ValidationErrors.Capital.AlreadyExists);
        _capitals.DidNotReceive().Create(Arg.Any<Capital>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_TwoCardsWithTheSameNewName_IsRejected()
    {
        // Act
        var result = await _sut.Handle(Command(true, New("*1234", "Same"), New("*9999", "same")), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(ValidationErrors.Capital.AlreadyExists);
        _capitals.DidNotReceive().Create(Arg.Any<Capital>());
    }

    [Fact]
    public async Task Handle_NewCapitalForACardInAnUnsupportedCurrency_IsRejected()
    {
        // Arrange
        ReturnStatement(_dollars with { Currency = "XXX" });

        // Act
        var result = await _sut.Handle(Command(true, New("*9999", "Odd card")), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Statement.UnknownCurrency);
    }

    [Fact]
    public async Task Handle_ManagedOrForeignCapital_IsRejectedBeforeAnythingIsImported()
    {
        // Arrange
        _existing.IsManaged = true;

        // Act
        var managed = await _sut.Handle(Command(true, Existing("*1234", 1)), CancellationToken.None);

        // Assert
        managed.Errors.Should().Contain(DomainErrors.Capital.Managed);

        // Arrange
        _capitals.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns((Capital?)null);

        // Act
        var missing = await _sut.Handle(Command(true, Existing("*1234", 7)), CancellationToken.None);

        // Assert
        missing.Errors.Should().Contain(DomainErrors.General.NotFound("capital"));
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_UnreadableFile_ReturnsTheParserError()
    {
        // Arrange
        _parser.Parse(Arg.Any<byte[]>()).Returns(Result.Failure<ParsedStatement>(DomainErrors.Statement.Unreadable));

        // Act
        var result = await _sut.Handle(Command(true, Existing("*1234", 1)), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Statement.Unreadable);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_RowLaterTodayThanNow_IsStampedWithNowNotTheFuture()
    {
        // Arrange
        ReturnStatement(new StatementRow(new DateTimeOffset(2026, 12, 4, 12, 0, 0, TimeSpan.Zero), "*1234", "Lunch", -50m, "UAH", null));

        // Act
        var result = await _sut.Handle(Command(true, Existing("*1234", 1)), CancellationToken.None);

        // Assert
        result.Value.Imported.Should().Be(1);
        _expenses.Received(1).Create(Arg.Is<Expense>(e => e.PaymentDate == Now));
    }

    private static StatementCardTarget Existing(
        string card,
        int capitalId,
        StatementBalanceMode mode = StatementBalanceMode.Leave)
        => new(card, capitalId, null, mode);

    private static StatementCardTarget New(
        string card,
        string name,
        StatementBalanceMode mode = StatementBalanceMode.Leave)
        => new(card, null, name, mode);

    private static ImportStatementCommand Command(params StatementCardTarget[] targets)
        => new(File, true, targets, null, null, null);

    private static ImportStatementCommand Command(
        bool import,
        params StatementCardTarget[] targets)
        => new(File, !import, targets, 11, 21, null);

    private static ImportStatementCommand Command(
        bool import,
        string[]? include,
        params StatementCardTarget[] targets)
        => new(File, !import, targets, 11, 21, include);

    private void ReturnStatement(params StatementRow[] rows)
        => _parser.Parse(Arg.Any<byte[]>()).Returns(Result.Success(new ParsedStatement(rows, [])));

    private void ReturnCategories(params Category[] all)
    {
        _categories
            .GetAllAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>())
            .Returns(call => all.Where(c => call.Arg<ISpecification<Category>>().Criteria!.Compile()(c)).ToList());
        _categories
            .GetAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>())
            .Returns(call => all.FirstOrDefault(c => call.Arg<ISpecification<Category>>().Criteria!.Compile()(c)));
    }
}
