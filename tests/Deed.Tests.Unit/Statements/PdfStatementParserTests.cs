using Deed.Application.Statements;
using Deed.Domain.Errors;
using Deed.Infrastructure.Statements;
using FluentAssertions;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace Deed.Tests.Unit.Statements;

public sealed class PdfStatementParserTests
{
    private readonly PdfStatementParser _sut = new();

    [Fact]
    public void Parse_GeneratedStatementPdf_ReadsTheTableFromTheTextLayer()
    {
        // Arrange
        var pdf = BuildPdf(
            ["Date", "Description", "Amount", "Balance"],
            ["26.11.2026", "Salary November", "+30000.00", "31000.00"],
            ["27.11.2026", "Silpo groceries", "-150.50", "30849.50"]);

        // Act
        var result = _sut.Parse(pdf);

        // Assert
        result.IsSuccess.Should().BeTrue();
        var rows = result.Value.Rows;
        rows.Should().HaveCount(2);
        rows[0].Date.Date.Should().Be(new DateTime(2026, 11, 26, 0, 0, 0, DateTimeKind.Utc));
        rows[0].Description.Should().Be("Salary November");
        rows[0].Amount.Should().Be(30000.00m);
        rows[1].Description.Should().Be("Silpo groceries");
        rows[1].Amount.Should().Be(-150.50m);
        result.Value.ClosingBalance.Should().Be(30849.50m);
    }

    [Fact]
    public void Parse_TableSplitOverTwoPages_ReadsBothPages()
    {
        // Arrange
        using var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);

        foreach (var (date, text, amount) in new[] { ("01.12.2026", "First", "-10.00"), ("02.12.2026", "Second", "-20.00") })
        {
            var page = builder.AddPage(PageSize.A4);
            WriteLine(page, font, 800, ["Date", "Description", "Amount"]);
            WriteLine(page, font, 780, [date, text, amount]);
        }

        // Act
        var result = _sut.Parse(builder.Build());

        // Assert
        result.Value.Rows.Select(r => r.Description).Should().Equal("First", "Second");
    }

    [Fact]
    public void Parse_PdfWithoutATransactionTable_FailsWithNoTransactions()
    {
        // Arrange
        using var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        WriteLine(builder.AddPage(PageSize.A4), font, 800, ["Hello", "world"]);

        // Act
        var result = _sut.Parse(builder.Build());

        // Assert
        result.Errors.Should().Contain(DomainErrors.Statement.NoTransactions);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a pdf at all")]
    [InlineData("%PDF-1.4 but then garbage that is not a document")]
    public void Parse_NotAReadablePdf_FailsWithUnreadable(string content)
    {
        // Act
        var result = _sut.Parse(System.Text.Encoding.UTF8.GetBytes(content));

        // Assert
        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().Contain(DomainErrors.Statement.Unreadable);
    }

    [Fact]
    public void Parse_MoreThanTheAllowedPages_IsRejected()
    {
        // Arrange
        using var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);

        for (var i = 0; i <= StatementLimits.MaxPages; i++)
        {
            WriteLine(builder.AddPage(PageSize.A4), font, 800, ["Page"]);
        }

        // Act
        var result = _sut.Parse(builder.Build());

        // Assert
        result.Errors.Should().Contain(DomainErrors.Statement.TooLarge);
    }

    internal static byte[] BuildPdf(string[] header, params string[][] rows)
    {
        using var builder = new PdfDocumentBuilder();
        var font = builder.AddStandard14Font(Standard14Font.Helvetica);
        var page = builder.AddPage(PageSize.A4);
        WriteLine(page, font, 800, header);

        for (var i = 0; i < rows.Length; i++)
        {
            WriteLine(page, font, 780 - i * 20, rows[i]);
        }

        return builder.Build();
    }

    private static void WriteLine(PdfPageBuilder page, PdfDocumentBuilder.AddedFont font, double y, string[] cells)
    {
        double[] columns = [40, 120, 330, 420, 500];

        for (var i = 0; i < cells.Length; i++)
        {
            page.AddText(cells[i], 10, new PdfPoint(columns[i], y), font);
        }
    }
}
