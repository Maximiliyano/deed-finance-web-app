using System.Globalization;
using Deed.Domain.Errors;
using Deed.Domain.Results;

namespace Deed.Application.Statements;

internal static class StatementTableParser
{
    private const double LineTolerance = 3.0;
    private const double MaxContinuationGap = 14.0;
    private const int MinHeaderColumns = 3;

    internal static Result<ParsedStatement> Parse(IReadOnlyList<IReadOnlyList<StatementWord>> pages)
    {
        var lines = pages.SelectMany(GroupLines).ToList();
        var rows = new List<ParsedRow>();
        var warnings = new List<string>();
        List<Column>? header = null;
        ParsedRow? current = null;
        decimal? closing = null;
        string? iban = null;
        var skipped = 0;

        foreach (var line in lines)
        {
            var text = string.Join(' ', line.Select(w => w.Text));

            iban ??= StatementValues.FindIban(text);
            closing = ReadClosingBalance(text) ?? closing;

            var candidate = ReadHeader(line);

            if (candidate is not null)
            {
                header = candidate;
                current = null;

                continue;
            }

            if (header is null)
            {
                continue;
            }

            var cells = ReadCells(line, header);
            var started = TryReadRow(line, cells, out var row, out var hasDate);

            if (started)
            {
                row!.LastY = line[0].Y;
                rows.Add(row);
                current = row;
            }
            else if (hasDate)
            {
                skipped++;
                current = null;
            }
            else if (current is not null && IsContinuation(cells) && line[0].Y > current.LastY && line[0].Y - current.LastY <= MaxContinuationGap)
            {
                current.Description = $"{current.Description} {cells.GetValueOrDefault(StatementColumnRole.Description)}".Trim();
                current.LastY = line[0].Y;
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

        if (skipped > 0)
        {
            warnings.Add($"{skipped.ToString(CultureInfo.InvariantCulture)} line(s) with a date but no readable amount were skipped.");
        }

        var chronological = rows[0].Date > rows[^1].Date ? Enumerable.Reverse(rows).ToList() : rows;
        var ordered = chronological.OrderBy(r => r.Date).ToList();

        closing ??= chronological.LastOrDefault(r => r.Balance is not null)?.Balance;

        return Result.Success(new ParsedStatement(
            [.. ordered.Select(r => new StatementRow(r.Date, r.Description, r.Amount, r.Currency, r.Balance))],
            closing,
            iban,
            warnings));
    }

    private static List<List<StatementWord>> GroupLines(IReadOnlyList<StatementWord> words)
    {
        var lines = new List<List<StatementWord>>();
        var lineY = double.NaN;

        foreach (var word in words.OrderBy(w => w.Y).ThenBy(w => w.Left))
        {
            if (lines.Count == 0 || Math.Abs(word.Y - lineY) > LineTolerance)
            {
                lines.Add([]);
                lineY = word.Y;
            }

            lines[^1].Add(word);
        }

        return [.. lines.Select(l => l.OrderBy(w => w.Left).ToList())];
    }

    private static List<Column>? ReadHeader(List<StatementWord> line)
    {
        var columns = new List<Column>();
        var index = 0;

        while (index < line.Count)
        {
            var matched = false;

            for (var length = Math.Min(StatementColumns.MaxPhraseWords, line.Count - index); length >= 1; length--)
            {
                var phrase = string.Join(' ', line.Skip(index).Take(length).Select(w => StatementColumns.Normalize(w.Text)));

                if (!StatementColumns.TryGetRole(phrase, out var role))
                {
                    continue;
                }

                columns.Add(new Column(role, line[index].Left, line[index + length - 1].Right));
                index += length;
                matched = true;

                break;
            }

            if (!matched)
            {
                index++;
            }
        }

        var roles = columns.Select(c => c.Role).ToHashSet();
        var valid = columns.Count >= MinHeaderColumns
            && roles.Contains(StatementColumnRole.Date)
            && (roles.Contains(StatementColumnRole.Amount) || roles.Contains(StatementColumnRole.Debit) || roles.Contains(StatementColumnRole.Credit));

        return valid ? columns : null;
    }

    private static Dictionary<StatementColumnRole, string> ReadCells(List<StatementWord> line, List<Column> header)
    {
        var cells = new Dictionary<StatementColumnRole, List<string>>();
        var hasTimeColumn = header.Any(c => c.Role == StatementColumnRole.Time);
        var leading = true;

        foreach (var word in line)
        {
            StatementColumnRole role;

            if (leading && StatementValues.IsTimeToken(word.Text) && hasTimeColumn)
            {
                role = StatementColumnRole.Time;
            }
            else if (leading && (StatementValues.IsDateToken(word.Text) || StatementValues.IsTimeToken(word.Text)))
            {
                role = StatementColumnRole.Date;
            }
            else
            {
                leading = false;
                role = header
                    .OrderBy(c => Gap(word, c))
                    .ThenBy(c => Math.Abs(word.Center - c.Center))
                    .First().Role;
            }

            if (!cells.TryGetValue(role, out var parts))
            {
                parts = [];
                cells[role] = parts;
            }

            parts.Add(word.Text);
        }

        return cells.ToDictionary(c => c.Key, c => string.Join(' ', c.Value));
    }

    private static double Gap(StatementWord word, Column column)
    {
        if (word.Right < column.Left)
        {
            return column.Left - word.Right;
        }

        return word.Left > column.Right ? word.Left - column.Right : 0;
    }

    private static bool TryReadRow(
        List<StatementWord> line,
        Dictionary<StatementColumnRole, string> cells,
        out ParsedRow? row,
        out bool hasDate)
    {
        row = null;
        hasDate = false;

        var dateText = cells.GetValueOrDefault(StatementColumnRole.Date) ?? string.Empty;

        if (!StatementValues.TryParseDate(dateText, out var date)
            && !StatementValues.TryParseDate(string.Join(' ', line.Take(2).Select(w => w.Text)), out date))
        {
            return false;
        }

        hasDate = true;

        if (!dateText.Contains(':', StringComparison.Ordinal)
            && cells.TryGetValue(StatementColumnRole.Time, out var timeText)
            && StatementValues.TryParseTime(timeText, out var time))
        {
            date = new DateTimeOffset(date.Year, date.Month, date.Day, time.Hours, time.Minutes, time.Seconds, TimeSpan.Zero);
        }

        if (!TryReadAmount(cells, out var amount, out var currency))
        {
            return false;
        }

        if (cells.TryGetValue(StatementColumnRole.Currency, out var currencyText))
        {
            currency = StatementValues.FindCurrency(currencyText) ?? currency;
        }

        decimal? balance = null;

        if (cells.TryGetValue(StatementColumnRole.Balance, out var balanceText) && StatementValues.TryParseAmount(balanceText, out var parsedBalance, out _))
        {
            balance = parsedBalance;
        }

        row = new ParsedRow
        {
            Date = date,
            Description = (cells.GetValueOrDefault(StatementColumnRole.Description) ?? string.Empty).Trim(),
            Amount = amount,
            Currency = currency,
            Balance = balance
        };

        return true;
    }

    private static bool TryReadAmount(Dictionary<StatementColumnRole, string> cells, out decimal amount, out string? currency)
    {
        amount = 0m;
        currency = null;

        if (cells.TryGetValue(StatementColumnRole.Amount, out var amountText) && StatementValues.TryParseAmount(amountText, out amount, out currency))
        {
            return true;
        }

        if (cells.TryGetValue(StatementColumnRole.Debit, out var debitText)
            && StatementValues.TryParseAmount(debitText, out var debit, out currency)
            && debit != 0)
        {
            amount = -Math.Abs(debit);

            return true;
        }

        if (cells.TryGetValue(StatementColumnRole.Credit, out var creditText)
            && StatementValues.TryParseAmount(creditText, out var credit, out currency)
            && credit != 0)
        {
            amount = Math.Abs(credit);

            return true;
        }

        return false;
    }

    private static bool IsContinuation(Dictionary<StatementColumnRole, string> cells)
        => cells.ContainsKey(StatementColumnRole.Description)
            && cells.Keys.All(k => k is StatementColumnRole.Description or StatementColumnRole.Ignore);

    private static decimal? ReadClosingBalance(string line)
    {
        var upper = line.ToUpperInvariant();

        if (!StatementColumns.ClosingBalancePhrases.Any(p => upper.Contains(p, StringComparison.Ordinal)))
        {
            return null;
        }

        var amounts = StatementValues.FindAmounts(line);

        return amounts.Count > 0 ? amounts[^1] : null;
    }

    private sealed record Column(StatementColumnRole Role, double Left, double Right)
    {
        internal double Center => (Left + Right) / 2;
    }

    private sealed class ParsedRow
    {
        public required DateTimeOffset Date { get; init; }

        public required string Description { get; set; }

        public required decimal Amount { get; init; }

        public string? Currency { get; init; }

        public decimal? Balance { get; init; }

        public double LastY { get; set; }
    }
}
