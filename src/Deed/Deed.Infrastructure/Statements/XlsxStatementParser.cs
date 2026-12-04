using System.IO.Compression;
using System.Xml;
using Deed.Application.Statements;
using Deed.Domain.Errors;
using Deed.Domain.Results;
using Serilog;

namespace Deed.Infrastructure.Statements;

internal sealed class XlsxStatementParser : IStatementParser
{
    private static readonly byte[] ZipSignature = "PK"u8.ToArray();

    public Result<ParsedStatement> Parse(byte[] content)
    {
        if (content.Length < ZipSignature.Length || !content.AsSpan(0, ZipSignature.Length).SequenceEqual(ZipSignature))
        {
            return Result.Failure<ParsedStatement>(DomainErrors.Statement.Unreadable);
        }

        List<List<string>> grid;

        try
        {
            grid = XlsxGridReader.ReadFirstSheet(content);
        }
        catch (Exception ex) when (ex is InvalidDataException or XmlException or InvalidOperationException or IOException or ArgumentException or NotSupportedException)
        {
            Log.Warning(ex, "A statement spreadsheet could not be read");

            return Result.Failure<ParsedStatement>(DomainErrors.Statement.Unreadable);
        }

        return StatementGridParser.Parse([.. grid.Select(line => (IReadOnlyList<string>)line)]);
    }
}
