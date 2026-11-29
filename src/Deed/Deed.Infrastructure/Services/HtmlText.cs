using System.Net;
using System.Text.RegularExpressions;

namespace Deed.Infrastructure.Services;

internal static partial class HtmlText
{
    internal static string ToPlain(string html)
    {
        var withCells = CellEnds().Replace(html, " ");
        var withBreaks = LineBreaks().Replace(withCells, "\n");
        var withoutTags = Tags().Replace(withBreaks, string.Empty);
        var decoded = WebUtility.HtmlDecode(withoutTags);
        var lines = decoded
            .Split('\n')
            .Select(line => Spaces().Replace(line, " ").Trim());

        return Blanks().Replace(string.Join('\n', lines), "\n\n").Trim();
    }

    [GeneratedRegex(@"<\s*(br\s*/?|/p|/h[1-6]|/li|/tr|/div|/ul|/table)\s*>", RegexOptions.IgnoreCase)]
    private static partial Regex LineBreaks();

    [GeneratedRegex(@"<\s*/t[dh]\s*>", RegexOptions.IgnoreCase)]
    private static partial Regex CellEnds();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex Tags();

    [GeneratedRegex(@"[ \t]+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"\n{3,}")]
    private static partial Regex Blanks();
}
