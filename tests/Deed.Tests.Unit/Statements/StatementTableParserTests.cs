using Deed.Application.Statements;
using Deed.Domain.Errors;
using FluentAssertions;

namespace Deed.Tests.Unit.Statements;

public sealed class StatementTableParserTests
{
    private const double CharWidth = 5;

    [Fact]
    public void Parse_UkrainianStatementWithSignedAmounts_ReadsRowsInChronologicalOrder()
    {
        // Arrange
        var page = Page(
            Line(20, (40, "Дата"), (110, "Опис"), (320, "Сума"), (400, "Валюта"), (460, "Залишок")),
            Line(40, (40, "26.11.2026"), (110, "Зарплата"), (320, "+30000.00"), (400, "UAH"), (460, "31000.00")),
            Line(60, (40, "27.11.2026"), (110, "Silpo"), (320, "-150,50"), (400, "UAH"), (460, "30849.50")));

        // Act
        var result = StatementTableParser.Parse([page]);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var rows = result.Value.Rows;
        rows.Should().HaveCount(2);
        rows[0].Should().Be(new StatementRow(new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero), "Зарплата", 30000.00m, "UAH", 31000.00m));
        rows[1].Amount.Should().Be(-150.50m);
        rows[1].Description.Should().Be("Silpo");
        result.Value.ClosingBalance.Should().Be(30849.50m);
    }

    [Fact]
    public void Parse_SeparateDebitAndCreditColumns_SignsTheAmounts()
    {
        // Arrange
        var page = Page(
            Line(20, (40, "Date"), (110, "Description"), (300, "Debit"), (370, "Credit"), (440, "Balance")),
            Line(40, (40, "01.03.2026"), (110, "Rent"), (300, "5000.00"), (440, "1000.00")),
            Line(60, (40, "02.03.2026"), (110, "Salary"), (370, "7000.00"), (440, "8000.00")));

        // Act
        var result = StatementTableParser.Parse([page]);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Rows.Select(r => r.Amount).Should().Equal(-5000.00m, 7000.00m);
        result.Value.Rows.Select(r => r.Description).Should().Equal("Rent", "Salary");
    }

    [Fact]
    public void Parse_TimeInItsOwnColumnOrNextToTheDate_IsAppliedToTheDate()
    {
        // Arrange
        var page = Page(
            Line(20, (40, "Дата"), (100, "Час"), (140, "Опис"), (340, "Сума")),
            Line(40, (40, "26.11.2026"), (100, "14:05"), (140, "Coffee"), (340, "-60.00")),
            Line(60, (40, "26.11.2026"), (90, "09:30"), (140, "Bus"), (340, "-10.00")));

        // Act
        var result = StatementTableParser.Parse([page]);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Rows.Select(r => r.Date.TimeOfDay).Should().Equal(new TimeSpan(9, 30, 0), new TimeSpan(14, 5, 0));
        result.Value.Rows.Select(r => r.Description).Should().Equal("Bus", "Coffee");
    }

    [Fact]
    public void Parse_WrappedDescription_IsJoinedIntoTheRowAbove()
    {
        // Arrange
        var page = Page(
            Line(20, (40, "Date"), (110, "Description"), (340, "Amount")),
            Line(40, (40, "05.04.2026"), (110, "Transfer to"), (340, "-500.00")),
            Line(52, (110, "Ivan Petrenko")),
            Line(72, (40, "06.04.2026"), (110, "Cafe"), (340, "-80.00")));

        // Act
        var result = StatementTableParser.Parse([page]);

        // Assert
        result.Value.Rows.Should().HaveCount(2);
        result.Value.Rows[0].Description.Should().Be("Transfer to Ivan Petrenko");
        result.Value.Rows[1].Description.Should().Be("Cafe");
    }

    [Fact]
    public void Parse_HeaderRepeatedOnEveryPage_IsNotTreatedAsARow()
    {
        // Arrange
        var first = Page(
            Line(20, (40, "Date"), (110, "Description"), (340, "Amount")),
            Line(40, (40, "05.04.2026"), (110, "Cafe"), (340, "-80.00")));
        var second = Page(
            Line(20, (40, "Date"), (110, "Description"), (340, "Amount")),
            Line(40, (40, "06.04.2026"), (110, "Taxi"), (340, "-120.00")));

        // Act
        var result = StatementTableParser.Parse([first, second]);

        // Assert
        result.Value.Rows.Select(r => r.Description).Should().Equal("Cafe", "Taxi");
    }

    [Fact]
    public void Parse_NewestFirst_ReturnsOldestFirstAndTakesTheClosingBalanceFromTheNewestRow()
    {
        // Arrange
        var page = Page(
            Line(20, (40, "Date"), (110, "Description"), (340, "Amount"), (420, "Balance")),
            Line(40, (40, "10.05.2026"), (110, "Shop"), (340, "-100.00"), (420, "900.00")),
            Line(60, (40, "09.05.2026"), (110, "Salary"), (340, "1000.00"), (420, "1000.00")));

        // Act
        var result = StatementTableParser.Parse([page]);

        // Assert
        result.Value.Rows.Select(r => r.Description).Should().Equal("Salary", "Shop");
        result.Value.ClosingBalance.Should().Be(900.00m);
    }

    [Fact]
    public void Parse_ClosingBalanceLine_WinsOverTheLastRowBalance()
    {
        // Arrange
        var page = Page(
            Line(20, (40, "Date"), (110, "Description"), (340, "Amount"), (420, "Balance")),
            Line(40, (40, "10.05.2026"), (110, "Shop"), (340, "-100.00"), (420, "900.00")),
            Line(70, (40, "Closing"), (90, "balance:"), (150, "850,00"), (200, "UAH")));

        // Act
        var result = StatementTableParser.Parse([page]);

        // Assert
        result.Value.ClosingBalance.Should().Be(850.00m);
    }

    [Fact]
    public void Parse_AmountInTransactionCurrencyColumn_IsIgnoredInFavourOfTheCardAmount()
    {
        // Arrange
        var page = Page(
            Line(20, (40, "Дата"), (110, "Опис"), (260, "Сума в валюті картки"), (400, "Сума в валюті операції")),
            Line(40, (40, "26.11.2026"), (110, "Amazon"), (260, "-420.00"), (400, "-10.00")));

        // Act
        var result = StatementTableParser.Parse([page]);

        // Assert
        result.Value.Rows.Should().ContainSingle().Which.Amount.Should().Be(-420.00m);
    }

    [Fact]
    public void Parse_AccountIbanInTheHeaderText_IsReturned()
    {
        // Arrange
        var page = Page(
            Line(5, (40, "Statement"), (110, "UA213223130000026007233566001")),
            Line(20, (40, "Date"), (110, "Description"), (340, "Amount")),
            Line(40, (40, "05.04.2026"), (110, "Cafe"), (340, "-80.00")));

        // Act
        var result = StatementTableParser.Parse([page]);

        // Assert
        result.Value.AccountIban.Should().Be("UA213223130000026007233566001");
    }

    [Fact]
    public void Parse_RowWithADateButNoAmount_IsSkippedWithAWarning()
    {
        // Arrange
        var page = Page(
            Line(20, (40, "Date"), (110, "Description"), (340, "Amount")),
            Line(40, (40, "05.04.2026"), (110, "Cafe"), (340, "-80.00")),
            Line(60, (40, "06.04.2026"), (110, "Pending item"), (340, "n/a")));

        // Act
        var result = StatementTableParser.Parse([page]);

        // Assert
        result.Value.Rows.Should().ContainSingle();
        result.Value.Warnings.Should().ContainSingle().Which.Should().Contain("1 line(s)");
    }

    [Fact]
    public void Parse_NoTransactionTable_FailsWithNoTransactions()
    {
        // Arrange
        var page = Page(Line(20, (40, "Just"), (90, "some"), (140, "text")));

        // Act
        var result = StatementTableParser.Parse([page]);

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().Contain(DomainErrors.Statement.NoTransactions);
    }

    [Fact]
    public void Parse_HeaderWithoutAnyRows_FailsWithNoTransactions()
    {
        // Arrange
        var page = Page(Line(20, (40, "Date"), (110, "Description"), (340, "Amount")));

        // Act
        var result = StatementTableParser.Parse([page]);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Statement.NoTransactions);
    }

    [Fact]
    public void Parse_MoreRowsThanTheLimit_FailsWithTooManyRows()
    {
        // Arrange
        var lines = new List<List<StatementWord>> { Line(0, (40, "Date"), (110, "Description"), (340, "Amount")) };

        for (var i = 1; i <= StatementLimits.MaxRows + 1; i++)
        {
            lines.Add(Line(i * 10, (40, "05.04.2026"), (110, "Row"), (340, "-1.00")));
        }

        // Act
        var result = StatementTableParser.Parse([lines.SelectMany(l => l).ToList()]);

        // Assert
        result.Errors.Should().Contain(DomainErrors.Statement.TooManyRows);
    }

    private static List<StatementWord> Page(params List<StatementWord>[] lines) => [.. lines.SelectMany(l => l)];

    private static List<StatementWord> Line(double y, params (double X, string Text)[] words)
        => [.. words.Select(w => new StatementWord(w.Text, w.X, w.X + w.Text.Length * CharWidth, y))];
}
