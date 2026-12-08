using System.Text.RegularExpressions;

namespace Deed.Infrastructure.Persistence.Postgres;

internal static partial class PostgresIndexFilter
{
    public static string Rewrite(
        string filter,
        IReadOnlySet<string> booleanColumns)
    {
        var rewritten = BitComparison().Replace(
            filter,
            match => RewriteComparison(match, booleanColumns));

        return BracketedIdentifier().Replace(rewritten, "\"$1\"");
    }

    private static string RewriteComparison(
        Match match,
        IReadOnlySet<string> booleanColumns)
    {
        var column = match.Groups[1].Value;

        if (!booleanColumns.Contains(column))
        {
            return match.Value;
        }

        var value = match.Groups[2].Value == "1" ? "true" : "false";

        return $"[{column}] = {value}";
    }

    [GeneratedRegex(@"\[(\w+)\]")]
    private static partial Regex BracketedIdentifier();

    [GeneratedRegex(@"\[(\w+)\]\s*=\s*([01])\b")]
    private static partial Regex BitComparison();
}
