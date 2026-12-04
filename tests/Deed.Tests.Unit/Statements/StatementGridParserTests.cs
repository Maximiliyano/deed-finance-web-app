using Deed.Application.Statements;
using Deed.Domain.Errors;
using FluentAssertions;

namespace Deed.Tests.Unit.Statements;

public sealed class StatementGridParserTests
{
    private static readonly string[] UkrainianHeader =
    [
        "Дата", "Категорія", "Картка", "Опис операції", "Сума в валюті картки", "Валюта картки",
        "Сума в валюті транзакції", "Валюта транзакції", "Залишок на кінець періоду", "Валюта залишку"
    ];

    [Fact]
    public void Parse_PrivatLayout_ReadsEveryColumnOfEveryRow()
    {
        // Arrange
        var grid = Grid(
            UkrainianHeader,
            ["26.11.2026 14:05:00", "Супермаркети", "*1234", "Silpo", "-150,50", "UAH", "-150,50", "UAH", "30849,50", "UAH"],
            ["27.11.2026 09:00:00", "Одяг", "*1234", "Zara", "-420.00", "UAH", "-10.00", "EUR", "30429.50", "UAH"]);

        // Act
        var result = StatementGridParser.Parse(grid);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Rows.Should().HaveCount(2);
        result.Value.Rows[0].Should().Be(new StatementRow(
            new DateTimeOffset(2026, 11, 26, 14, 5, 0, TimeSpan.Zero), "*1234", "Silpo", -150.50m, "UAH", 30849.50m, "Супермаркети", -150.50m, "UAH"));
        result.Value.Rows[1].OriginalAmount.Should().Be(-10m);
        result.Value.Rows[1].OriginalCurrency.Should().Be("EUR");
        result.Value.Warnings.Should().BeEmpty();
    }

    [Fact]
    public void Parse_EnglishHeaders_AreRecognised()
    {
        // Arrange
        var grid = Grid(
            ["Date", "Category", "Card", "Description", "Amount in card currency", "Card currency", "Rest at the end of the period"],
            ["2026-11-26", "Food", "5375", "Shop", "-10", "USD", "90"]);

        // Act
        var result = StatementGridParser.Parse(grid);

        // Assert
        result.Value.Rows.Should().ContainSingle().Which.Should().Be(new StatementRow(
            new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero), "5375", "Shop", -10m, "USD", 90m, "Food"));
    }

    [Fact]
    public void Parse_TitleRowsAboveTheHeader_AreSkipped()
    {
        // Arrange
        var grid = Grid(
            ["Statement of account"],
            [],
            UkrainianHeader,
            ["26.11.2026", "", "*1", "Shop", "-1", "UAH", "", "", "", ""]);

        // Act
        var result = StatementGridParser.Parse(grid);

        // Assert
        result.Value.Rows.Should().ContainSingle().Which.Category.Should().BeNull();
    }

    [Fact]
    public void Parse_NewestFirst_ReturnsOldestFirst()
    {
        // Arrange
        var grid = Grid(
            UkrainianHeader,
            ["28.11.2026", "", "*1", "C", "-1", "UAH", "", "", "7", "UAH"],
            ["27.11.2026", "", "*1", "B", "-1", "UAH", "", "", "8", "UAH"],
            ["26.11.2026", "", "*1", "A", "-1", "UAH", "", "", "9", "UAH"]);

        // Act
        var result = StatementGridParser.Parse(grid);

        // Assert
        result.Value.Rows.Select(r => r.Description).Should().Equal("A", "B", "C");
    }

    [Fact]
    public void Parse_ExcelSerialDatesAndNumericCells_AreAccepted()
    {
        // Arrange
        var grid = Grid(UkrainianHeader, ["46352.5", "", "*1", "Shop", "-150.5", "UAH", "", "", "100", "UAH"]);

        // Act
        var result = StatementGridParser.Parse(grid);

        // Assert
        result.Value.Rows.Should().ContainSingle().Which.Date.Should().Be(new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero));
    }

    [Fact]
    public void Parse_RowWithoutAReadableDateOrAmount_IsSkippedWithAWarning()
    {
        // Arrange
        var grid = Grid(
            UkrainianHeader,
            ["26.11.2026", "", "*1", "Shop", "-1", "UAH", "", "", "", ""],
            ["Total", "", "", "", "-1", "", "", "", "", ""],
            ["27.11.2026", "", "*1", "Pending", "n/a", "UAH", "", "", "", ""]);

        // Act
        var result = StatementGridParser.Parse(grid);

        // Assert
        result.Value.Rows.Should().ContainSingle();
        result.Value.Warnings.Should().ContainSingle().Which.Should().Contain("2 row(s)");
    }

    [Fact]
    public void Parse_OnlyPositiveAmounts_WarnsThatEverythingLooksLikeAnIncome()
    {
        // Arrange
        var grid = Grid(UkrainianHeader, ["26.11.2026", "", "*1", "Shop", "10", "UAH", "", "", "", ""]);

        // Act
        var result = StatementGridParser.Parse(grid);

        // Assert
        result.Value.Warnings.Should().ContainSingle().Which.Should().Contain("No negative amounts");
    }

    [Fact]
    public void Parse_RowWithoutACard_UsesADefaultCard()
    {
        // Arrange
        var grid = Grid(["Дата", "Опис операції", "Сума"], ["26.11.2026", "Shop", "-5"]);

        // Act
        var result = StatementGridParser.Parse(grid);

        // Assert
        result.Value.Rows.Should().ContainSingle().Which.Card.Should().Be("Card");
    }

    [Fact]
    public void Parse_NoHeader_FailsWithNoTransactions()
    {
        // Act
        var result = StatementGridParser.Parse(Grid(["just", "text"], ["26.11.2026", "x"]));

        // Assert
        result.Errors.Should().Contain(DomainErrors.Statement.NoTransactions);
    }

    [Fact]
    public void Parse_HeaderWithoutRows_FailsWithNoTransactions()
    {
        // Act
        var result = StatementGridParser.Parse(Grid(UkrainianHeader));

        // Assert
        result.Errors.Should().Contain(DomainErrors.Statement.NoTransactions);
    }

    [Fact]
    public void Parse_MoreRowsThanTheLimit_FailsWithTooManyRows()
    {
        // Arrange
        var lines = new List<IReadOnlyList<string>> { UkrainianHeader };
        lines.AddRange(Enumerable.Range(0, StatementLimits.MaxRows + 1).Select(_ => (IReadOnlyList<string>)["26.11.2026", "", "*1", "Row", "-1", "UAH", "", "", "", ""]));

        // Act
        var result = StatementGridParser.Parse(lines);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Statement.TooManyRows);
    }

    [Fact]
    public void Group_SplitsRowsByCardAndTakesTheNewestBalanceAsTheClosingOne()
    {
        // Arrange
        var date = new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);
        StatementRow[] rows =
        [
            new(date, "*1", "a", -1m, "UAH", 100m),
            new(date.AddDays(1), "*2", "b", -1m, "USD", 50m),
            new(date.AddDays(2), "*1", "c", -1m, "UAH", 90m),
            new(date.AddDays(3), "*1", "d", -1m, "UAH", null)
        ];

        // Act
        var groups = StatementCards.Group(rows);

        // Assert
        groups.Select(g => g.Card).Should().Equal("*1", "*2");
        groups[0].Currency.Should().Be("UAH");
        groups[0].ClosingBalance.Should().Be(90m);
        groups[0].RowIndexes.Should().Equal(0, 2, 3);
        groups[1].ClosingBalance.Should().Be(50m);
    }

    private static List<IReadOnlyList<string>> Grid(params string[][] lines) => [.. lines.Select(l => (IReadOnlyList<string>)l)];
}
