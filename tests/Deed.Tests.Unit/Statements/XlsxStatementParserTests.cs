using System.IO.Compression;
using System.Text;
using Deed.Application.Statements;
using Deed.Domain.Errors;
using Deed.Infrastructure.Statements;
using Deed.Tests.Common.Files;
using FluentAssertions;

namespace Deed.Tests.Unit.Statements;

public sealed class XlsxStatementParserTests
{
    private static readonly object?[] Header =
    [
        "Дата", "Категорія", "Картка", "Опис операції", "Сума в валюті картки", "Валюта картки",
        "Сума в валюті транзакції", "Валюта транзакції", "Залишок на кінець періоду", "Валюта залишку"
    ];

    private readonly XlsxStatementParser _sut = new();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Parse_GeneratedWorkbook_ReadsTheRowsWithSharedAndInlineStrings(bool inlineStrings)
    {
        // Arrange
        var file = XlsxBuilder.Build(
            [
                Header,
                ["26.11.2026 14:05:00", "Супермаркети & їжа", "*1234", "Silpo <Kyiv>", -150.5, "UAH", -150.5, "UAH", 30849.5, "UAH"],
                ["27.11.2026 09:00:00", "Зарплата", "*5678", "Salary", 30000, "UAH", 30000, "UAH", 31000, "UAH"]
            ],
            inlineStrings);

        // Act
        var result = _sut.Parse(file);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Rows.Should().HaveCount(2);
        result.Value.Rows[0].Should().Be(new StatementRow(
            new DateTimeOffset(2026, 11, 26, 14, 5, 0, TimeSpan.Zero), "*1234", "Silpo <Kyiv>", -150.5m, "UAH", 30849.5m, "Супермаркети & їжа", -150.5m, "UAH"));
        result.Value.Rows[1].Card.Should().Be("*5678");
        result.Value.Rows[1].Amount.Should().Be(30000m);
    }

    [Fact]
    public void Parse_NumericExcelDatesAndAnEmptyColumn_KeepTheColumnsAligned()
    {
        // Arrange
        var file = XlsxBuilder.Build(
            [
                Header,
                [46352.5, null, "*1234", "Shop", -10, "UAH", null, null, 90, "UAH"]
            ]);

        // Act
        var result = _sut.Parse(file);

        // Assert
        var row = result.Value.Rows.Should().ContainSingle().Subject;
        row.Date.Should().Be(new DateTimeOffset(2026, 11, 26, 12, 0, 0, TimeSpan.Zero));
        row.Category.Should().BeNull();
        row.Card.Should().Be("*1234");
        row.Balance.Should().Be(90m);
        row.OriginalAmount.Should().BeNull();
    }

    [Fact]
    public void Parse_WorkbookWithoutATransactionTable_FailsWithNoTransactions()
    {
        // Act
        var result = _sut.Parse(XlsxBuilder.Build([["hello", "world"]]));

        // Assert
        result.Errors.Should().Contain(DomainErrors.Statement.NoTransactions);
    }

    [Fact]
    public void Parse_ZipThatIsNotAWorkbook_FailsWithUnreadable()
    {
        // Arrange
        using var stream = new MemoryStream();

        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var writer = new StreamWriter(archive.CreateEntry("readme.txt").Open());
            writer.Write("not a workbook");
        }

        // Act
        var result = _sut.Parse(stream.ToArray());

        // Assert
        result.Errors.Should().Contain(DomainErrors.Statement.Unreadable);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a spreadsheet")]
    [InlineData("PK but then garbage that is not a zip archive")]
    public void Parse_NotAReadableXlsx_FailsWithUnreadable(string content)
    {
        // Act
        var result = _sut.Parse(Encoding.UTF8.GetBytes(content));

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().Contain(DomainErrors.Statement.Unreadable);
    }

    [Fact]
    public void Parse_WorksheetWithADoctype_IsRejectedInsteadOfBeingExpanded()
    {
        // Arrange
        using var stream = new MemoryStream();

        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            Write(archive, "xl/workbook.xml", "<workbook/>");
            Write(archive, "xl/worksheets/sheet1.xml", "<!DOCTYPE x [<!ENTITY a \"boom\">]><worksheet><sheetData><row><c r=\"A1\"><v>&a;</v></c></row></sheetData></worksheet>");
        }

        // Act
        var result = _sut.Parse(stream.ToArray());

        // Assert
        result.Errors.Should().Contain(DomainErrors.Statement.Unreadable);
    }

    private static void Write(
        ZipArchive archive,
        string path,
        string content)
    {
        using var writer = new StreamWriter(archive.CreateEntry(path).Open());
        writer.Write(content);
    }
}
