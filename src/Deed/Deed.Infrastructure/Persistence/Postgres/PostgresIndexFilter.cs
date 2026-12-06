using System.Text.RegularExpressions;

namespace Deed.Infrastructure.Persistence.Postgres;

internal static partial class PostgresIndexFilter
{
    public static string Rewrite(string filter)
    {
        var quoted = BracketedIdentifier().Replace(filter, "\"$1\"");

        return BitComparison().Replace(quoted, match => match.Groups[1].Value == "1" ? "= true" : "= false");
    }

    [GeneratedRegex(@"\[(\w+)\]")]
    private static partial Regex BracketedIdentifier();

    [GeneratedRegex(@"=\s*([01])\b")]
    private static partial Regex BitComparison();
}
