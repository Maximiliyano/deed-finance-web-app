using Deed.Application.Auth;
using Deed.Application.Capitals.Commands.ImportStatement;
using Deed.Application.Statements;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Errors;
using Deed.Domain.Providers;
using Deed.Domain.Repositories;
using Deed.Domain.Results;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.Capitals.Commands;

public sealed class ImportCapitalStatementCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);
    private static readonly byte[] Pdf = [1, 2, 3];

    private readonly IUser _user = Substitute.For<IUser>();
    private readonly ICapitalRepository _capitals = Substitute.For<ICapitalRepository>();
    private readonly IExpenseRepository _expenses = Substitute.For<IExpenseRepository>();
    private readonly IIncomeRepository _incomes = Substitute.For<IIncomeRepository>();
    private readonly ICategoryRepository _categories = Substitute.For<ICategoryRepository>();
    private readonly IStatementParser _parser = Substitute.For<IStatementParser>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly ImportCapitalStatementCommandHandler _sut;

    private readonly Capital _capital = new(1) { Name = "Privat24 salary", Balance = 1000m, Currency = CurrencyType.UAH };
    private readonly StatementRow _salary = new(new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero), "Salary", 30000m, "UAH", 31000m);
    private readonly StatementRow _shop = new(new DateTimeOffset(2026, 11, 27, 12, 0, 0, TimeSpan.Zero), "Silpo", -150m, "UAH", 30850m);

    public ImportCapitalStatementCommandHandlerTests()
    {
        _user.Id.Returns("owner");
        _clock.UtcNow.Returns(Now);
        _capitals.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns(_capital);
        _expenses.GetBankExternalIdsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(new HashSet<string>());
        _incomes.GetBankExternalIdsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(new HashSet<string>());
        _expenses.GetAllAsync(Arg.Any<ISpecification<Expense>>(), Arg.Any<CancellationToken>()).Returns(new List<Expense>());
        _incomes.GetAllAsync(Arg.Any<ISpecification<Income>>(), Arg.Any<CancellationToken>()).Returns(new List<Income>());
        ReturnStatement(_salary, _shop);

        _sut = new ImportCapitalStatementCommandHandler(_user, _capitals, _expenses, _incomes, _categories, _parser, _clock, _unitOfWork);
    }

    [Fact]
    public async Task Handle_DryRun_ClassifiesEveryRowAndChangesNothing()
    {
        // Arrange
        var ids = StatementRowIds.Create([_salary, _shop]);
        _incomes.GetBankExternalIdsAsync(1, Arg.Any<CancellationToken>()).Returns(new HashSet<string> { ids[0] });

        // Act
        var result = await _sut.Handle(Command(dryRun: true), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.DryRun.Should().BeTrue();
        result.Value.Imported.Should().Be(0);
        result.Value.Rows.Select(r => r.Status).Should().Equal("Duplicate", "New");
        result.Value.Rows.Select(r => r.Id).Should().Equal(ids);
        result.Value.Currency.Should().Be("UAH");
        _expenses.DidNotReceive().Create(Arg.Any<Expense>());
        _incomes.DidNotReceive().Create(Arg.Any<Income>());
        _capital.Balance.Should().Be(1000m);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ManualEntryWithTheSameAmountNearTheDate_IsFlaggedOnceAsAPossibleDuplicate()
    {
        // Arrange
        ReturnStatement(_shop, _shop with { Date = _shop.Date.AddDays(1) });
        _expenses
            .GetAllAsync(Arg.Any<ISpecification<Expense>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Expense> { new(9) { Amount = 150m, PaymentDate = _shop.Date.AddDays(-1), CapitalId = 1, CategoryId = 3 } });

        // Act
        var result = await _sut.Handle(Command(dryRun: true), CancellationToken.None);

        // Assert
        result.Value.Rows.Select(r => r.Status).Should().Equal("PossibleDuplicate", "New");
    }

    [Fact]
    public async Task Handle_ManualEntryOutsideTheWindowOrOfTheOtherDirection_IsNotADuplicate()
    {
        // Arrange
        _expenses
            .GetAllAsync(Arg.Any<ISpecification<Expense>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Expense> { new(9) { Amount = 150m, PaymentDate = _shop.Date.AddDays(-5), CapitalId = 1, CategoryId = 3 } });
        _incomes
            .GetAllAsync(Arg.Any<ISpecification<Income>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Income> { new(8) { Amount = 150m, PaymentDate = _shop.Date, CapitalId = 1, CategoryId = 3 } });

        // Act
        var result = await _sut.Handle(Command(dryRun: true), CancellationToken.None);

        // Assert
        result.Value.Rows.Select(r => r.Status).Should().Equal("New", "New");
    }

    [Fact]
    public async Task Handle_RowsOfAnotherCurrencyOrInTheFutureOrOutgoingFromSavings_AreBlocked()
    {
        // Arrange
        _capital.OnlyForSavings = true;
        ReturnStatement(
            _salary with { Currency = "USD" },
            _salary with { Date = Now.AddDays(1), Description = "Tomorrow" },
            _shop,
            _salary with { Date = Now, Description = "Today" });

        // Act
        var result = await _sut.Handle(Command(dryRun: true), CancellationToken.None);

        // Assert
        result.Value.Rows.Select(r => r.Status).Should().Equal("CurrencyMismatch", "FutureDate", "SavingsOnly", "New");
    }

    [Fact]
    public async Task Handle_Import_CreatesIncomeAndExpenseWithBankIdsAndLeavesTheBalanceByDefault()
    {
        // Arrange
        var ids = StatementRowIds.Create([_salary, _shop]);
        SetCategories((10, CategoryType.Incomes), (20, CategoryType.Expenses));

        // Act
        var result = await _sut.Handle(Command(income: 10, expense: 20), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Imported.Should().Be(2);
        result.Value.BalanceChange.Should().Be(0m);
        _incomes.Received(1).Create(Arg.Is<Income>(i =>
            i.Amount == 30000m && i.CategoryId == 10 && i.CapitalId == 1 && i.BankExternalId == ids[0] && i.Purpose == "Salary" && i.PaymentDate == _salary.Date));
        _expenses.Received(1).Create(Arg.Is<Expense>(e =>
            e.Amount == 150m && e.CategoryId == 20 && e.CapitalId == 1 && e.BankExternalId == ids[1] && e.Purpose == "Silpo"));
        _capital.Balance.Should().Be(1000m);
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ApplyMode_AddsTheSignedSumOfTheImportedRowsToTheBalance()
    {
        // Arrange
        SetCategories((10, CategoryType.Incomes), (20, CategoryType.Expenses));

        // Act
        var result = await _sut.Handle(Command(income: 10, expense: 20, mode: StatementBalanceMode.Apply), CancellationToken.None);

        // Assert
        result.Value.BalanceChange.Should().Be(29850m);
        _capital.Balance.Should().Be(30850m);
    }

    [Fact]
    public async Task Handle_SetClosingMode_SetsTheBalanceToTheStatementClosingBalance()
    {
        // Arrange
        SetCategories((10, CategoryType.Incomes), (20, CategoryType.Expenses));

        // Act
        var result = await _sut.Handle(Command(income: 10, expense: 20, mode: StatementBalanceMode.SetClosing), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        _capital.Balance.Should().Be(30850m);
        result.Value.BalanceChange.Should().Be(29850m);
    }

    [Fact]
    public async Task Handle_SetClosingWithoutAReadableClosingBalance_FailsAndChangesNothing()
    {
        // Arrange
        _parser.Parse(Arg.Any<byte[]>()).Returns(Result.Success(new ParsedStatement([_salary], null, null, [])));
        SetCategory(10, CategoryType.Incomes);

        // Act
        var result = await _sut.Handle(Command(income: 10, mode: StatementBalanceMode.SetClosing), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Statement.ClosingBalanceMissing);
        _incomes.DidNotReceive().Create(Arg.Any<Income>());
        _capital.Balance.Should().Be(1000m);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_IncludeIds_ImportsOnlyThoseRowsIncludingAPossibleDuplicateTheUserTicked()
    {
        // Arrange
        var ids = StatementRowIds.Create([_salary, _shop]);
        SetCategory(20, CategoryType.Expenses);
        _expenses
            .GetAllAsync(Arg.Any<ISpecification<Expense>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Expense> { new(9) { Amount = 150m, PaymentDate = _shop.Date, CapitalId = 1, CategoryId = 3 } });

        // Act
        var result = await _sut.Handle(Command(expense: 20, include: [ids[1]]), CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Imported.Should().Be(1);
        _expenses.Received(1).Create(Arg.Is<Expense>(e => e.BankExternalId == ids[1]));
        _incomes.DidNotReceive().Create(Arg.Any<Income>());
    }

    [Fact]
    public async Task Handle_PossibleDuplicateNotTicked_IsNotImportedWhenNoIdsAreGiven()
    {
        // Arrange
        SetCategory(10, CategoryType.Incomes);
        _expenses
            .GetAllAsync(Arg.Any<ISpecification<Expense>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Expense> { new(9) { Amount = 150m, PaymentDate = _shop.Date, CapitalId = 1, CategoryId = 3 } });

        // Act
        var result = await _sut.Handle(Command(income: 10), CancellationToken.None);

        // Assert
        result.Value.Imported.Should().Be(1);
        _expenses.DidNotReceive().Create(Arg.Any<Expense>());
    }

    [Fact]
    public async Task Handle_IncludeIdsOfDuplicatesOrBlockedRows_AreNeverImported()
    {
        // Arrange
        var ids = StatementRowIds.Create([_salary, _shop]);
        _incomes.GetBankExternalIdsAsync(1, Arg.Any<CancellationToken>()).Returns(new HashSet<string> { ids[0] });
        SetCategory(10, CategoryType.Incomes);

        // Act
        var result = await _sut.Handle(Command(income: 10, include: [ids[0], "pdf:unknown"]), CancellationToken.None);

        // Assert
        result.Value.Imported.Should().Be(0);
        _incomes.DidNotReceive().Create(Arg.Any<Income>());
    }

    [Fact]
    public async Task Handle_MissingCategoryForASelectedDirection_FailsAndChangesNothing()
    {
        // Arrange
        SetCategory(10, CategoryType.Incomes);

        // Act
        var result = await _sut.Handle(Command(income: 10, expense: null, mode: StatementBalanceMode.Apply), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.CategoryRequired);
        _incomes.DidNotReceive().Create(Arg.Any<Income>());
        _capital.Balance.Should().Be(1000m);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CategoryOfTheWrongType_FailsAndChangesNothing()
    {
        // Arrange
        SetCategory(10, CategoryType.Expenses);

        // Act
        var result = await _sut.Handle(Command(income: 10, include: [StatementRowIds.Create([_salary, _shop])[0]]), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Bank.CategoryTypeMismatch);
        _incomes.DidNotReceive().Create(Arg.Any<Income>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_UnknownCategory_FailsWithNotFound()
    {
        // Act
        var result = await _sut.Handle(Command(income: 99, include: [StatementRowIds.Create([_salary, _shop])[0]]), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.General.NotFound("category"));
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ManagedCapital_IsRejectedBeforeParsingTheFile()
    {
        // Arrange
        _capital.IsManaged = true;

        // Act
        var result = await _sut.Handle(Command(dryRun: true), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Capital.Managed);
        _parser.DidNotReceive().Parse(Arg.Any<byte[]>());
    }

    [Fact]
    public async Task Handle_CapitalOfAnotherUser_IsNotFound()
    {
        // Arrange
        _capitals.GetAsync(Arg.Any<ISpecification<Capital>>(), Arg.Any<CancellationToken>()).Returns((Capital?)null);

        // Act
        var result = await _sut.Handle(Command(dryRun: true), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.General.NotFound("capital"));
        _parser.DidNotReceive().Parse(Arg.Any<byte[]>());
    }

    [Fact]
    public async Task Handle_UnreadableFile_ReturnsTheParserErrorAndChangesNothing()
    {
        // Arrange
        _parser.Parse(Arg.Any<byte[]>()).Returns(Result.Failure<ParsedStatement>(DomainErrors.Statement.Unreadable));

        // Act
        var result = await _sut.Handle(Command(), CancellationToken.None);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Statement.Unreadable);
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_FutureDatedAfterNoon_IsImportedWithTodaysTimestampNotTheFutureOne()
    {
        // Arrange
        var today = new StatementRow(new DateTimeOffset(2026, 12, 4, 12, 0, 0, TimeSpan.Zero), "Lunch", -50m, "UAH", null);
        ReturnStatement(today);
        SetCategory(20, CategoryType.Expenses);

        // Act
        var result = await _sut.Handle(Command(expense: 20), CancellationToken.None);

        // Assert
        result.Value.Imported.Should().Be(1);
        _expenses.Received(1).Create(Arg.Is<Expense>(e => e.PaymentDate == Now));
    }

    private ImportCapitalStatementCommand Command(
        bool dryRun = false,
        int? income = null,
        int? expense = null,
        StatementBalanceMode mode = StatementBalanceMode.Leave,
        string[]? include = null)
        => new(1, Pdf, dryRun, income, expense, mode, include);

    private void ReturnStatement(params StatementRow[] rows)
        => _parser.Parse(Arg.Any<byte[]>()).Returns(Result.Success(new ParsedStatement(rows, rows.LastOrDefault()?.Balance, null, [])));

    private void SetCategory(int id, CategoryType type) => SetCategories((id, type));

    private void SetCategories(params (int Id, CategoryType Type)[] categories)
    {
        var sequence = categories.Select(c => new Category(c.Id) { Name = "c", Type = c.Type }).ToArray();

        _categories
            .GetAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>())
            .Returns(sequence[0], sequence[1..]);
    }
}
