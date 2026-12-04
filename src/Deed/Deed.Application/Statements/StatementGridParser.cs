using System.Globalization;
using Deed.Domain.Errors;
using Deed.Domain.Results;

namespace Deed.Application.Statements;

internal static class StatementGridParser
{
    private const int HeaderSearchRows = 30;
    private const string DefaultCard = "Card";

    internal static Result<ParsedStatement> Parse(IReadOnlyList<IReadOnlyList<string>> grid)
    {
        var headerIndex = FindHeader(grid, out var columns);

        if (headerIndex < 0)
        {
            return Result.Failure<ParsedStatement>(DomainErrors.Statement.NoTransactions);
        }

        var rows = new List<StatementRow>();
        var skipped = 0;

        foreach (var line in grid.Skip(headerIndex + 1))
        {
            if (line.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            var row = ReadRow(line, columns);

            if (row is null)
            {
                skipped++;
            }
            else
            {
                rows.Add(row);
            }
        }

        if (rows.Count == 0)
        {
            return Result.Failure<ParsedStatement>(DomainErrors.Statement.NoTransactions);
        }

        if (rows.Count > StatementLimits.MaxRows)
        {
            return Result.Failure<ParsedStatement>(DomainErrors.Statement.TooManyRows);
        }

        var warnings = new List<string>();

        if (skipped > 0)
        {
            warnings.Add($"{skipped.ToString(CultureInfo.InvariantCulture)} row(s) without a readable date or amount were skipped.");
        }

        if (rows.All(r => r.Amount >= 0))
        {
            warnings.Add("No negative amounts were found, so every row would be imported as an income. Check the file.");
        }

        var chronological = rows[0].Date > rows[^1].Date ? Enumerable.Reverse(rows) : rows;

        return Result.Success(new ParsedStatement([.. chronological.OrderBy(r => r.Date)], warnings));
    }

    private static int FindHeader(
        IReadOnlyList<IReadOnlyList<string>> grid,
        out Dictionary<StatementColumnRole, int> columns)
    {
        columns = [];

        for (var index = 0; index < Math.Min(grid.Count, HeaderSearchRows); index++)
        {
            var found = new Dictionary<StatementColumnRole, int>();

            for (var column = 0; column < grid[index].Count; column++)
            {
                if (StatementColumns.TryGetRole(grid[index][column], out var role))
                {
                    found.TryAdd(role, column);
                }
            }

            if (found.ContainsKey(StatementColumnRole.Date) && found.ContainsKey(StatementColumnRole.Amount))
            {
                columns = found;

                return index;
            }
        }

        return -1;
    }

    private static StatementRow? ReadRow(
        IReadOnlyList<string> line,
        Dictionary<StatementColumnRole, int> columns)
    {
        if (!StatementValues.TryParseDate(Cell(line, columns, StatementColumnRole.Date), out var date)
            || !StatementValues.TryParseAmount(Cell(line, columns, StatementColumnRole.Amount), out var amount))
        {
            return null;
        }

        var card = Cell(line, columns, StatementColumnRole.Card).Trim();
        var category = Cell(line, columns, StatementColumnRole.Category).Trim();

        decimal? balance = StatementValues.TryParseAmount(Cell(line, columns, StatementColumnRole.Balance), out var rest) ? rest : null;
        decimal? original = StatementValues.TryParseAmount(Cell(line, columns, StatementColumnRole.OriginalAmount), out var originalAmount) ? originalAmount : null;

        return new StatementRow(
            date,
            card.Length == 0 ? DefaultCard : card,
            Cell(line, columns, StatementColumnRole.Description).Trim(),
            amount,
            StatementValues.NormalizeCurrency(Cell(line, columns, StatementColumnRole.Currency)),
            balance,
            category.Length == 0 ? null : category,
            original,
            StatementValues.NormalizeCurrency(Cell(line, columns, StatementColumnRole.OriginalCurrency)));
    }

    private static string Cell(
        IReadOnlyList<string> line,
        Dictionary<StatementColumnRole, int> columns,
        StatementColumnRole role)
        => columns.TryGetValue(role, out var index) && index < line.Count ? line[index] : string.Empty;
}
