namespace Deed.Application.BankNotifications.Import;

internal readonly record struct MccRange(
    int From,
    int To,
    BankCategoryConcept Concept);
