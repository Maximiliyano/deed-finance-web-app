namespace Deed.Application.BankConnections.Statements;

public sealed record StatementMailPollResult(int Seen, int Processed, int Created, int Skipped)
{
    public static StatementMailPollResult Empty { get; } = new(0, 0, 0, 0);
}
