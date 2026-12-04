namespace Deed.Application.Statements;

internal enum StatementColumnRole
{
    Ignore,
    Date,
    Time,
    Description,
    Amount,
    Debit,
    Credit,
    Currency,
    Balance
}

internal static class StatementColumns
{
    private static readonly Dictionary<string, StatementColumnRole> Phrases = Build();

    internal static readonly int MaxPhraseWords = Phrases.Keys.Max(p => p.Count(c => c == ' ') + 1);

    internal static readonly string[] ClosingBalancePhrases = [.. new[]
    {
        "залишок на кінець",
        "вихідний залишок",
        "closing balance",
        "ending balance",
        "balance at end",
        "balance end"
    }.Select(p => p.ToUpperInvariant())];

    internal static bool TryGetRole(string phrase, out StatementColumnRole role) => Phrases.TryGetValue(phrase, out role);

    internal static string Normalize(string word) => word.Trim().Trim(':', ';', ',', '.').ToUpperInvariant();

    private static Dictionary<string, StatementColumnRole> Build()
    {
        var map = new Dictionary<string, StatementColumnRole>(StringComparer.Ordinal);

        void Add(StatementColumnRole role, params string[] phrases)
        {
            foreach (var phrase in phrases)
            {
                map[phrase.ToUpperInvariant()] = role;
            }
        }

        Add(StatementColumnRole.Date, "дата", "дата операції", "дата проведення", "дата транзакції", "дата і час", "дата та час", "дата/час", "date", "transaction date", "posting date", "date and time", "date/time");
        Add(StatementColumnRole.Time, "час", "time");
        Add(StatementColumnRole.Description, "опис", "опис операції", "призначення", "призначення платежу", "деталі", "деталі операції", "контрагент", "description", "details", "merchant", "narrative", "purpose", "payee");
        Add(StatementColumnRole.Amount, "сума", "сума в валюті картки", "сума в валюті рахунку", "сума в валюті рахунка", "сума операції", "amount", "sum", "card amount", "amount in card currency", "amount in account currency");
        Add(StatementColumnRole.Debit, "витрати", "списання", "дебет", "debit", "withdrawal", "withdrawals", "expense", "paid out", "money out");
        Add(StatementColumnRole.Credit, "надходження", "зарахування", "кредит", "credit", "deposit", "deposits", "income", "paid in", "money in");
        Add(StatementColumnRole.Currency, "валюта", "вал", "currency", "ccy");
        Add(StatementColumnRole.Balance, "залишок", "залишок на рахунку", "залишок на картці", "залишок після операції", "баланс", "balance");
        Add(StatementColumnRole.Ignore, "сума в валюті операції", "сума у валюті операції", "transaction amount", "amount in transaction currency", "курс", "rate", "комісія", "commission", "fee", "категорія", "category", "картка", "card", "mcc", "кешбек", "cashback", "статус", "status", "рахунок", "account", "номер", "no", "№");

        return map;
    }
}
