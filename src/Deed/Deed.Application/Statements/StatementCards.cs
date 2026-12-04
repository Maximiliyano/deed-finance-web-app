namespace Deed.Application.Statements;

internal static class StatementCards
{
    internal static IReadOnlyList<StatementCard> Group(IReadOnlyList<StatementRow> rows)
    {
        var groups = new List<StatementCard>();

        foreach (var card in rows.Select(r => r.Card).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var indexes = Enumerable.Range(0, rows.Count).Where(i => string.Equals(rows[i].Card, card, StringComparison.OrdinalIgnoreCase)).ToList();

            groups.Add(new StatementCard(
                card,
                indexes.Select(i => rows[i].Currency).FirstOrDefault(c => c is not null),
                indexes.Select(i => rows[i].Balance).LastOrDefault(b => b is not null),
                indexes));
        }

        return groups;
    }
}
