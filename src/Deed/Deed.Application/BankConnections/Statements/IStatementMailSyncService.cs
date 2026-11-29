namespace Deed.Application.BankConnections.Statements;

public interface IStatementMailSyncService
{
    Task<StatementMailPollResult> PollAsync(IReadOnlySet<string>? keys, CancellationToken cancellationToken);
}
