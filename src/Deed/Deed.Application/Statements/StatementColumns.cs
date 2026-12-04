namespace Deed.Application.Statements;

internal static class StatementColumns
{
    private static readonly Dictionary<string, StatementColumnRole> Headers = Build();

    internal static bool TryGetRole(
        string header,
        out StatementColumnRole role) => Headers.TryGetValue(Normalize(header), out role);

    internal static string Normalize(string text)
        => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Trim(':', ';', ',', '.').ToUpperInvariant();

    private static Dictionary<string, StatementColumnRole> Build()
    {
        var map = new Dictionary<string, StatementColumnRole>(StringComparer.Ordinal);

        void Add(
            StatementColumnRole role,
            params string[] headers)
        {
            foreach (var header in headers)
            {
                map[Normalize(header)] = role;
            }
        }

        Add(StatementColumnRole.Date, "дата", "дата операції", "дата і час", "дата та час", "дата проведення", "date", "transaction date", "date and time");
        Add(StatementColumnRole.Category, "категорія", "category");
        Add(StatementColumnRole.Card, "картка", "карта", "card");
        Add(StatementColumnRole.Description, "опис", "опис операції", "призначення", "деталі операції", "description", "details");
        Add(StatementColumnRole.Amount, "сума в валюті картки", "сума в валюті карти", "сума", "amount in card currency", "card amount", "amount");
        Add(StatementColumnRole.Currency, "валюта картки", "валюта карти", "card currency", "currency");
        Add(StatementColumnRole.OriginalAmount, "сума в валюті транзакції", "сума в валюті операції", "amount in transaction currency", "transaction amount");
        Add(StatementColumnRole.OriginalCurrency, "валюта транзакції", "валюта операції", "transaction currency");
        Add(StatementColumnRole.Balance, "залишок на кінець періоду", "залишок після операції", "залишок", "rest at the end of the period", "balance", "rest");
        Add(StatementColumnRole.BalanceCurrency, "валюта залишку", "rest currency", "balance currency");

        return map;
    }
}
