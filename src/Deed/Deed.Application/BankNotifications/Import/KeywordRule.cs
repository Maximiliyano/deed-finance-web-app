namespace Deed.Application.BankNotifications.Import;

internal sealed record KeywordRule(
    BankCategoryConcept Concept,
    IReadOnlyList<KeywordNeedle> Needles)
{
    internal static KeywordRule Create(
        BankCategoryConcept concept,
        params string[] keywords)
        => new(concept, [.. keywords.Select(KeywordNeedle.Create)]);

    internal bool Matches(string normalizedText)
        => Needles.Any(n => n.Matches(normalizedText));
}
