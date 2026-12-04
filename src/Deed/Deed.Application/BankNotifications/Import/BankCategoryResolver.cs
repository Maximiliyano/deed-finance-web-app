using System.Text;
using Deed.Application.Categories.Response;
using Deed.Domain.Enums;

namespace Deed.Application.BankNotifications.Import;

internal static class BankCategoryResolver
{
    private const int MinPrefixLength = 4;

    internal static BankCategorySuggestion? Resolve(
        BankTransactionDirection direction,
        int? mcc,
        string? counterparty,
        string? purpose,
        IReadOnlyList<CategoryResponse> categories)
    {
        if (direction == BankTransactionDirection.None || categories.Count == 0)
        {
            return null;
        }

        var outgoing = direction == BankTransactionDirection.Outgoing;
        var type = outgoing ? CategoryType.Expenses : CategoryType.Incomes;
        var candidates = categories.Where(c => c.Type == type && !c.IsDeleted).ToList();

        if (candidates.Count == 0)
        {
            return null;
        }

        foreach (var concept in Concepts(outgoing, mcc, counterparty, purpose))
        {
            if (Find(candidates, concept) is { } category)
            {
                return new BankCategorySuggestion(category.Id, category.Name);
            }
        }

        return null;
    }

    internal static BankCategorySuggestion? ResolveFallback(
        BankTransactionDirection direction,
        IReadOnlyList<CategoryResponse> categories)
    {
        if (direction == BankTransactionDirection.None)
        {
            return null;
        }

        return ResolveConcept(direction, categories, BankCategoryConcept.Other);
    }

    internal static BankCategorySuggestion? ResolveConcept(
        BankTransactionDirection direction,
        IReadOnlyList<CategoryResponse> categories,
        BankCategoryConcept concept)
    {
        if (direction == BankTransactionDirection.None)
        {
            return null;
        }

        var type = direction == BankTransactionDirection.Outgoing ? CategoryType.Expenses : CategoryType.Incomes;
        var candidates = categories.Where(c => c.Type == type && !c.IsDeleted).ToList();

        return Find(candidates, concept) is { } category
            ? new BankCategorySuggestion(category.Id, category.Name)
            : null;
    }

    internal static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(text.Length + 2);
        builder.Append(' ');
        var lastSpace = true;

        foreach (var symbol in text)
        {
            if (char.IsLetterOrDigit(symbol))
            {
                builder.Append(char.ToLowerInvariant(symbol));
                lastSpace = false;
            }
            else if (!lastSpace)
            {
                builder.Append(' ');
                lastSpace = true;
            }
        }

        if (!lastSpace)
        {
            builder.Append(' ');
        }

        return builder.ToString();
    }

    private static IEnumerable<BankCategoryConcept> Concepts(
        bool outgoing,
        int? mcc,
        string? counterparty,
        string? purpose)
    {
        if (outgoing && mcc is { } code && ConceptOf(code) is { } byCode)
        {
            yield return byCode;
        }

        var text = Normalize($"{counterparty} {purpose}");

        if (text.Length == 0)
        {
            yield break;
        }

        foreach (var rule in outgoing ? BankCategoryRules.OutgoingKeywords : BankCategoryRules.IncomingKeywords)
        {
            if (rule.Matches(text))
            {
                yield return rule.Concept;
            }
        }
    }

    private static BankCategoryConcept? ConceptOf(int mcc)
    {
        foreach (var range in BankCategoryRules.MccRanges)
        {
            if (mcc >= range.From && mcc <= range.To)
            {
                return range.Concept;
            }
        }

        return null;
    }

    private static CategoryResponse? Find(
        List<CategoryResponse> categories,
        BankCategoryConcept concept)
    {
        if (!BankCategoryRules.Names.TryGetValue(concept, out var groups))
        {
            return null;
        }

        var tokens = categories
            .Select(c => (Category: c, Tokens: Normalize(c.Name).Split(' ', StringSplitOptions.RemoveEmptyEntries)))
            .ToList();

        foreach (var group in groups)
        {
            foreach (var (category, categoryTokens) in tokens)
            {
                if (group.Any(alias => categoryTokens.Any(token => IsMatch(token, alias))))
                {
                    return category;
                }
            }
        }

        return null;
    }

    private static bool IsMatch(
        string token,
        string alias)
        => string.Equals(token, alias, StringComparison.Ordinal)
            || alias.Length >= MinPrefixLength && token.StartsWith(alias, StringComparison.Ordinal);
}
