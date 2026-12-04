namespace Deed.Application.Statements;

public enum StatementRowStatus
{
    New = 0,
    Duplicate = 1,
    PossibleDuplicate = 2,
    CurrencyMismatch = 3,
    FutureDate = 4,
    SavingsOnly = 5
}
