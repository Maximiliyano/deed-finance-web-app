using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;
using Deed.Application.Statements;

namespace Deed.Infrastructure.Statements;

internal static class XlsxGridReader
{
    private const string SharedStringsPath = "xl/sharedStrings.xml";
    private const string WorkbookPath = "xl/workbook.xml";
    private const string SheetPrefix = "xl/worksheets/";
    private const int MaxColumns = 64;
    private const int MaxLines = 20000;

    internal static List<List<string>> ReadFirstSheet(byte[] content)
    {
        using var stream = new MemoryStream(content, writable: false);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);

        if (archive.Entries.Sum(e => e.Length) > StatementLimits.MaxUncompressedBytes || archive.GetEntry(WorkbookPath) is null)
        {
            throw new InvalidDataException("Not a spreadsheet");
        }

        var shared = ReadSharedStrings(archive);
        var sheet = archive.Entries
            .Where(e => e.FullName.StartsWith(SheetPrefix, StringComparison.Ordinal) && e.FullName.EndsWith(".xml", StringComparison.Ordinal))
            .OrderBy(e => e.FullName, StringComparer.Ordinal)
            .FirstOrDefault() ?? throw new InvalidDataException("No worksheet");

        return ReadSheet(sheet, shared);
    }

    private static List<string> ReadSharedStrings(ZipArchive archive)
    {
        var strings = new List<string>();
        var entry = archive.GetEntry(SharedStringsPath);

        if (entry is null)
        {
            return strings;
        }

        using var reader = CreateReader(entry);
        var builder = new StringBuilder();
        var inItem = false;

        while (!reader.EOF)
        {
            if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "si")
            {
                if (reader.IsEmptyElement)
                {
                    strings.Add(string.Empty);
                }
                else
                {
                    inItem = true;
                    builder.Clear();
                }

                reader.Read();
            }
            else if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "t" && inItem)
            {
                builder.Append(reader.ReadElementContentAsString());
            }
            else
            {
                if (reader.NodeType == XmlNodeType.EndElement && reader.LocalName == "si")
                {
                    strings.Add(builder.ToString());
                    inItem = false;
                }

                reader.Read();
            }
        }

        return strings;
    }

    private static List<List<string>> ReadSheet(
        ZipArchiveEntry entry,
        List<string> shared)
    {
        var lines = new List<List<string>>();
        using var reader = CreateReader(entry);

        List<string>? line = null;

        while (reader.Read())
        {
            if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "row")
            {
                line = [];
                lines.Add(line);

                if (lines.Count > MaxLines)
                {
                    throw new InvalidDataException("Too many rows");
                }
            }
            else if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "c" && line is not null)
            {
                var column = ColumnIndex(reader.GetAttribute("r"), line.Count);
                var type = reader.GetAttribute("t");
                var value = ReadCell(reader, type, shared);

                while (line.Count < column && line.Count < MaxColumns)
                {
                    line.Add(string.Empty);
                }

                if (column < MaxColumns)
                {
                    line.Add(value);
                }
            }
        }

        return lines;
    }

    private static string ReadCell(
        XmlReader reader,
        string? type,
        List<string> shared)
    {
        if (reader.IsEmptyElement)
        {
            return string.Empty;
        }

        var value = string.Empty;
        var inline = new StringBuilder();

        using (var cell = reader.ReadSubtree())
        {
            cell.Read();

            while (!cell.EOF)
            {
                if (cell.NodeType == XmlNodeType.Element && cell.LocalName == "v")
                {
                    value = cell.ReadElementContentAsString();
                }
                else if (cell.NodeType == XmlNodeType.Element && cell.LocalName == "t")
                {
                    inline.Append(cell.ReadElementContentAsString());
                }
                else
                {
                    cell.Read();
                }
            }
        }

        return type switch
        {
            "s" when int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index) && index >= 0 && index < shared.Count => shared[index],
            "inlineStr" => inline.ToString(),
            _ => value
        };
    }

    private static int ColumnIndex(
        string? reference,
        int fallback)
    {
        if (string.IsNullOrEmpty(reference))
        {
            return fallback;
        }

        var index = 0;

        foreach (var letter in reference.TakeWhile(char.IsLetter))
        {
            index = index * 26 + char.ToUpperInvariant(letter) - 'A' + 1;
        }

        return Math.Max(index - 1, 0);
    }

    private static XmlReader CreateReader(ZipArchiveEntry entry)
        => XmlReader.Create(
            entry.Open(),
            new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, CloseInput = true });
}
