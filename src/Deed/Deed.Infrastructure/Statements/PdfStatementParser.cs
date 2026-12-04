using Deed.Application.Statements;
using Deed.Domain.Errors;
using Deed.Domain.Results;
using Serilog;
using UglyToad.PdfPig;

namespace Deed.Infrastructure.Statements;

internal sealed class PdfStatementParser : IStatementParser
{
    private static readonly byte[] PdfSignature = "%PDF-"u8.ToArray();

    public Result<ParsedStatement> Parse(byte[] content)
    {
        if (content.Length < PdfSignature.Length || !content.AsSpan(0, PdfSignature.Length).SequenceEqual(PdfSignature))
        {
            return Result.Failure<ParsedStatement>(DomainErrors.Statement.Unreadable);
        }

        List<IReadOnlyList<StatementWord>> pages;

        try
        {
            using var document = PdfDocument.Open(content);

            if (document.NumberOfPages > StatementLimits.MaxPages)
            {
                return Result.Failure<ParsedStatement>(DomainErrors.Statement.TooLarge);
            }

            pages = [.. document.GetPages().Select(page => (IReadOnlyList<StatementWord>)
                [.. page.GetWords().Select(word => new StatementWord(
                    word.Text,
                    word.BoundingBox.Left,
                    word.BoundingBox.Right,
                    page.Height - word.BoundingBox.Centroid.Y))])];
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or NotSupportedException or IOException or FormatException or UglyToad.PdfPig.Core.PdfDocumentFormatException)
        {
            Log.Warning(ex, "A statement PDF could not be read");

            return Result.Failure<ParsedStatement>(DomainErrors.Statement.Unreadable);
        }

        return StatementTableParser.Parse(pages);
    }
}
