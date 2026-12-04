using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Deed.Application.Statements;

internal static class StatementRowIds
{
    private const string Prefix = "pdf:";
    private const int HashLength = 24;

    internal static IReadOnlyList<string> Create(IReadOnlyList<StatementRow> rows)
    {
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        var ids = new List<string>(rows.Count);

        foreach (var row in rows)
        {
            var key = string.Join(
                '|',
                row.Date.UtcDateTime.ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture),
                row.Card.ToUpperInvariant(),
                row.Amount.ToString("0.00", CultureInfo.InvariantCulture),
                row.Currency ?? string.Empty,
                string.Join(' ', row.Description.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant(),
                row.Balance?.ToString("0.00", CultureInfo.InvariantCulture) ?? string.Empty);

            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..HashLength];

            seen[hash] = seen.GetValueOrDefault(hash) + 1;
            ids.Add(seen[hash] == 1 ? $"{Prefix}{hash}" : $"{Prefix}{hash}-{seen[hash]}");
        }

        return ids;
    }
}
